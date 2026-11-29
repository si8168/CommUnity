using System.Security.Claims;
using System.Security.Cryptography;
using CommUnity.Api.Auth;
using CommUnity.Api.Data;
using CommUnity.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CommUnity.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public sealed class AdminController(
    CommUnityDbContext database,
    PushNotificationService pushService,
    EmailService emailService,
    ILogger<AdminController> logger) : ControllerBase
{
    public sealed record RoleChange(string Role);
    public sealed record StatusChange(bool IsDisabled);
    public sealed record UsernameChange(string Username);
    public sealed record ReviewDecision(string Status, string? Note);

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers() => Ok(await database.Users.AsNoTracking()
        .OrderBy(user => user.Username)
        .Select(user => new { user.Id, user.Username, user.Email, user.Role, user.IsDisabled, user.DateCreated, user.PointsBalance })
        .ToListAsync());

    [HttpPut("users/{id:int}/points")]
    public async Task<IActionResult> AdjustPoints(int id, [FromBody] PointsChange change, CancellationToken cancellationToken)
    {
        if (change is null || change.ExpectedBalance < 0 ||
            change.Delta is < -100_000 or > 100_000 or 0)
            return BadRequest("Enter a points change between 1 and 100,000.");

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var user = await database.Users.AsNoTracking()
            .Where(candidate => candidate.Id == id)
            .Select(candidate => new { candidate.Username })
            .FirstOrDefaultAsync(cancellationToken);
        if (user is null) return NotFound();

        var balance = await PointBalances.TryAdjustAsync(database, id, change.ExpectedBalance,
            change.Delta, cancellationToken);
        if (balance is null) return Conflict("The points balance changed. Refresh and try again.");

        int appliedDelta = balance.Value - change.ExpectedBalance;
        RecordAction("Unity Points adjusted", user.Username,
            $"Changed by {appliedDelta:+#;-#;0} to {balance.Value} points.");
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        try
        {
            if (appliedDelta != 0)
                await pushService.SendToUserAsync(
                    recipientUserId: id,
                    title: "Unity Points updated",
                    body: $"Your balance changed by {appliedDelta:+#;-#} to {balance.Value} Unity Points.",
                    data: new Dictionary<string, string> { ["type"] = "unity_points_adjusted" });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to send Unity Points notification to user {UserId}", id);
        }
        return Ok(new { PointsBalance = balance.Value });
    }

    [HttpGet("content-reports")]
    public async Task<IActionResult> GetContentReports() => Ok(await database.ReportedContent.AsNoTracking()
        .OrderBy(report => report.Status == "Open" ? 0 : 1)
        .ThenByDescending(report => report.CreatedAtUtc)
        .Take(100)
        .ToListAsync());

    [HttpPut("content-reports/{id:int}/review")]
    public async Task<IActionResult> ReviewContentReport(int id, ReviewDecision decision)
    {
        if (decision.Status is not ("Resolved" or "Dismissed") ||
            string.IsNullOrWhiteSpace(decision.Note) || decision.Note.Length > 1000)
            return BadRequest("Choose a valid decision and enter a note of at most 1000 characters.");
        var report = await database.ReportedContent.FindAsync(id);
        if (report is null) return NotFound();
        if (report.Status != "Open") return Conflict("This report has already been reviewed.");
        report.Status = decision.Status;
        report.ResolutionNote = decision.Note?.Trim() ?? string.Empty;
        report.ReviewedByUserId = CurrentUserId();
        report.ReviewedAtUtc = DateTime.UtcNow;
        RecordAction($"Report {decision.Status.ToLowerInvariant()}", $"{report.SubjectType} #{report.SubjectId}", report.ResolutionNote);
        await database.SaveChangesAsync();

        var pushBody = $"Your report on {report.SubjectType} #{report.SubjectId} was marked {decision.Status.ToLowerInvariant()}.";
        var reporter = await database.Users
            .AsNoTracking()
            .Where(u => u.Id == report.ReporterUserId)
            .Select(u => new
            {
                u.Email,
                u.PushNotificationsEnabled,
                u.ReportsPushEnabled,
                u.ReportsEmailEnabled
            })
            .FirstOrDefaultAsync();

        if (reporter is not null && reporter.PushNotificationsEnabled && reporter.ReportsPushEnabled)
        {
            await pushService.SendToUserAsync(
                recipientUserId: report.ReporterUserId,
                title: $"Content Report {decision.Status}",
                body: pushBody,
                data: new Dictionary<string, string>
                {
                    ["type"] = "content_report_reviewed",
                    ["contentReportId"] = report.Id.ToString(),
                    ["status"] = decision.Status
                });
        }

        if (reporter is not null && reporter.ReportsEmailEnabled && !string.IsNullOrWhiteSpace(reporter.Email))
        {
            try
            {
                await emailService.SendEmailAsync(
                    toEmail: reporter.Email,
                    subject: $"Content Report {decision.Status}: {report.SubjectType} #{report.SubjectId}",
                    body: $"{pushBody}\nNote: {report.ResolutionNote}");
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to send report review email to {ReporterEmail} for report {ReportId}",
                    reporter.Email, report.Id);
            }
        }

        return NoContent();
    }

    [HttpGet("history")]
    public async Task<IActionResult> GetHistory() => Ok(await database.ModerationHistory.AsNoTracking()
        .OrderByDescending(entry => entry.CreatedAtUtc)
        .Take(100)
        .ToListAsync());

    [HttpPut("users/{id:int}/role")]
    public async Task<IActionResult> SetRole(int id, RoleChange change)
    {
        if (change.Role is not ("Admin" or "Standard"))
            return BadRequest("Choose a supported role.");
        var user = await database.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (id == CurrentUserId()) return BadRequest("You cannot change your own role.");
        if (user.Role == change.Role) return NoContent();
        user.Role = change.Role;
        RecordAction("Role changed", user.Username, $"Assigned {change.Role} role.");
        await database.Sessions.Where(session => session.UserId == id).ExecuteDeleteAsync();
        await database.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("users/{id:int}/username")]
    public async Task<IActionResult> SetUsername(int id, UsernameChange change)
    {
        var username = change.Username?.Trim();
        if (string.IsNullOrWhiteSpace(username) || username.Length > 100)
            return BadRequest("Enter a username of 1 to 100 characters.");
        var user = await database.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (user.Username == username) return NoContent();
        if (await database.Users.AnyAsync(other => other.Id != id && other.Username == username))
            return Conflict("That username is already taken.");

        var previousUsername = user.Username;
        user.Username = username;
        RecordAction("Username changed", username,
            $"Changed from {previousUsername} to {username}.",
            id == CurrentUserId() ? username : null);
        await database.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("users/{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, StatusChange change)
    {
        var user = await database.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (id == CurrentUserId()) return BadRequest("You cannot change your own account status.");
        if (user.IsDisabled == change.IsDisabled) return NoContent();
        user.IsDisabled = change.IsDisabled;
        RecordAction(change.IsDisabled ? "Account disabled" : "Account enabled", user.Username, string.Empty);
        if (change.IsDisabled)
            await database.Sessions.Where(session => session.UserId == id).ExecuteDeleteAsync();
        await database.SaveChangesAsync();

        var statusTitle = change.IsDisabled ? "Account Disabled" : "Account Re-enabled";
        var statusBody = change.IsDisabled
            ? "Your CommUnity account has been disabled by an administrator."
            : "Your CommUnity account is active again.";

        await pushService.SendToUserAsync(
            recipientUserId: user.Id,
            title: statusTitle,
            body: statusBody,
            data: new Dictionary<string, string>
            {
                ["type"] = "account_status",
                ["isDisabled"] = change.IsDisabled.ToString().ToLowerInvariant()
            });

        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            try
            {
                await emailService.SendEmailAsync(user.Email, statusTitle, statusBody);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to send account status email to {Email} for user {UserId}",
                    user.Email, user.Id);
            }
        }

        return NoContent();
    }

    [HttpPut("users/{id:int}/password")]
    public async Task<IActionResult> ResetPassword(int id)
    {
        var user = await database.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (id == CurrentUserId()) return BadRequest("You cannot reset your own password here.");
        var temporaryPassword = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
        user.PasswordHash = PasswordHashing.Hash(temporaryPassword);
        RecordAction("Password reset", user.Username, "Temporary password generated; existing sessions ended.");
        await database.Sessions.Where(session => session.UserId == id).ExecuteDeleteAsync();
        await database.SaveChangesAsync();
        return Ok(new { TemporaryPassword = temporaryPassword });
    }

    [HttpDelete("users/{id:int}")]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var user = await database.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (id == CurrentUserId()) return BadRequest("You cannot delete your own account.");
        if (!user.IsDisabled) return Conflict("Disable the account before deleting it.");

        RecordAction("Account deleted", user.Username, "Disabled account permanently deleted; existing content retained.");
        database.Users.Remove(user);
        await database.SaveChangesAsync();
        return NoContent();
    }

    private int CurrentUserId() => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private void RecordAction(string action, string target, string details, string? actorName = null) =>
        database.ModerationHistory.Add(new ModerationHistoryEntry
        {
            ActorUserId = CurrentUserId(),
            ActorName = actorName ?? User.FindFirstValue(ClaimTypes.Name) ?? "Admin",
            Action = action,
            Target = target,
            Details = details
        });
}
