using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CommUnity.Api.Data;
using CommUnity.Api.Services;
using CommUnity.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Data;

namespace CommUnity.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ReportsController : ControllerBase
{
    private readonly CommUnityDbContext _context;
    private readonly PushNotificationService _pushService;
    private readonly EmailService _emailService;
    private readonly ILogger<ReportsController> _logger;

    public ReportsController(
        CommUnityDbContext context,
        PushNotificationService pushService,
        EmailService emailService,
        ILogger<ReportsController> logger)
    {
        _context = context;
        _pushService = pushService;
        _emailService = emailService;
        _logger = logger;
    }

    // Project only the small fields used by lists and details. ImageUrl can contain megabytes
    // of base64 data, so the query reads only whether an image exists.
    private IQueryable<Report> ProjectReports(IQueryable<Report> reports) =>
        reports.AsNoTracking().Select(report => new Report
        {
            Id = report.Id,
            Title = report.Title,
            Description = report.Description,
            Category = report.Category,
            Location = report.Location,
            ImageUrl = report.ImageUrl != null && EF.Functions.DataLength(report.ImageUrl) > 0
                ? "image" : null,
            Status = report.Status,
            UserId = report.UserId,
            AuthorDisplayName = _context.Users
                .Where(user => user.Id == report.UserId)
                .Select(user => user.Username)
                .FirstOrDefault(),
            Latitude = report.Latitude,
            Longitude = report.Longitude,
            DateSubmitted = report.DateSubmitted,
            DateCreated = report.DateCreated,
            Votes = report.Votes,
            LastChangedUtcTicks = report.LastChangedUtcTicks
        });

    private Report WithImageUrl(Report report)
    {
        if (report.ImageUrl is not null)
            report.ImageUrl = Url.Action(nameof(GetReportImage), "Reports", new { id = report.Id }, Request.Scheme);
        return report;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<Report>>> GetReports()
    {
        var reports = await ProjectReports(_context.Reports)
            .ToListAsync(HttpContext.RequestAborted);
        return reports.Select(WithImageUrl).ToList();
    }

    [HttpGet("sync")]
    [AllowAnonymous]
    public async Task<ActionResult<ReportSyncResponse>> SyncReports([FromQuery] long? since = null)
    {
        // Capture the cursor before querying. A write during the query is included again next time.
        var cursor = DateTime.UtcNow.Ticks;
        var fullSnapshot = !since.HasValue || since.Value <= 0 || since.Value > cursor;
        var query = fullSnapshot
            ? _context.Reports.AsQueryable()
            : _context.Reports.Where(report => report.LastChangedUtcTicks >= since!.Value);
        var reports = await ProjectReports(query).ToListAsync(HttpContext.RequestAborted);
        var deletedIds = fullSnapshot ? new List<int>() : await _context.ReportDeletions.AsNoTracking()
            .Where(deletion => deletion.DeletedAtUtcTicks >= since!.Value &&
                               deletion.DeletedAtUtcTicks <= cursor)
            .Select(deletion => deletion.ReportId).ToListAsync(HttpContext.RequestAborted);
        return new ReportSyncResponse
        {
            CursorUtcTicks = cursor,
            IsFullSnapshot = fullSnapshot,
            Reports = reports.Select(WithImageUrl).ToList(),
            DeletedReportIds = deletedIds
        };
    }

    [HttpGet("{id:int}/image")]
    [AllowAnonymous]
    public async Task<IActionResult> GetReportImage(int id)
    {
        var image = await _context.Reports.AsNoTracking()
            .Where(report => report.Id == id)
            .Select(report => report.ImageUrl)
            .SingleOrDefaultAsync(HttpContext.RequestAborted);
        if (string.IsNullOrWhiteSpace(image)) return NotFound();

        if (Uri.TryCreate(image, UriKind.Absolute, out var uri) &&
            uri.Scheme is "https" or "http")
            return Redirect(image);

        string? declaredContentType = null;
        if (image.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            var separator = image.IndexOf(',');
            if (separator < 0 ||
                !image[..separator].Contains(";base64", StringComparison.OrdinalIgnoreCase))
                return NotFound();
            declaredContentType = image[5..separator].Split(';')[0].ToLowerInvariant();
            image = image[(separator + 1)..];
        }

        try
        {
            var bytes = Convert.FromBase64String(image);
            if (bytes.Length == 0) return NotFound();

            var data = bytes.AsSpan();
            var contentType = data.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47 })
                ? "image/png"
                : data.StartsWith(new byte[] { 0x47, 0x49, 0x46, 0x38 })
                    ? "image/gif"
                    : data.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })
                        ? "image/jpeg"
                        : data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) &&
                          data[8..12].SequenceEqual("WEBP"u8)
                            ? "image/webp"
                            : "application/octet-stream";
            if (contentType == "application/octet-stream" &&
                declaredContentType is "image/webp" or "image/heic" or "image/heif")
                contentType = declaredContentType;
            Response.Headers.CacheControl = "public, max-age=86400";
            return File(bytes, contentType);
        }
        catch (FormatException)
        {
            return NotFound();
        }
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<Report>> GetReport(int id)
    {
        var report = await ProjectReports(_context.Reports.Where(report => report.Id == id))
            .SingleOrDefaultAsync(HttpContext.RequestAborted);
        return report is null ? NotFound() : WithImageUrl(report);
    }

    [HttpDelete("{id:int}")]
    [Authorize]
    public async Task<IActionResult> DeleteReport(int id)
    {
        if (id <= 0) return NotFound();
        var report = await _context.Reports.FindAsync(id);
        if (report is null) return NotFound();

        var isAdmin = User.IsInRole("Admin");
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (!isAdmin && report.UserId != userId) return Forbid();

        _context.Reports.Remove(report);
        _context.ReportDeletions.Add(new ReportDeletion
        {
            ReportId = id,
            DeletedAtUtcTicks = DateTime.UtcNow.Ticks
        });
        if (isAdmin)
            _context.ModerationHistory.Add(new ModerationHistoryEntry
            {
                ActorUserId = userId,
                ActorName = User.FindFirstValue(ClaimTypes.Name) ?? "Admin",
                Action = "Community report deleted",
                Target = $"Report #{id}",
                Details = $"Deleted '{report.Title[..Math.Min(report.Title.Length, 900)]}'."
            });
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<Report>> PostReport(Report report)
    {
        try
        {
            report.Id = 0;
            report.Votes = 0;
            report.DateSubmitted = DateTime.UtcNow;
            report.DateCreated = report.DateSubmitted;
            report.Status = "Active";
            report.LastChangedUtcTicks = report.DateSubmitted.Ticks;
            report.UserId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var claimUserId) && claimUserId > 0
                ? claimUserId : 0;
            report.AuthorDisplayName = report.UserId > 0
                ? (User.Identity?.Name ?? report.AuthorDisplayName)
                : null;

            _context.Reports.Add(report);
            await _context.SaveChangesAsync();

            var reportSummary = string.IsNullOrWhiteSpace(report.Title)
                ? $"your {report.Category} report"
                : $"'{report.Title}'";
            var adminSummary = string.IsNullOrWhiteSpace(report.Title)
                ? $"New {report.Category} report (#{report.Id}) submitted."
                : $"{report.Title} ({report.Category}, #{report.Id})";

            var admins = await _context.Users
                .AsNoTracking()
                .Where(u => !u.IsDisabled && u.Role == "Admin")
                .Select(u => new
                {
                    u.Id,
                    u.Email,
                    u.PushNotificationsEnabled,
                    u.ReportsPushEnabled,
                    u.ReportsEmailEnabled
                })
                .ToListAsync();

            foreach (var admin in admins)
            {
                if (admin.PushNotificationsEnabled && admin.ReportsPushEnabled)
                {
                    await _pushService.SendToUserAsync(
                        recipientUserId: admin.Id,
                        title: "New Community Report",
                        body: adminSummary,
                        data: new Dictionary<string, string>
                        {
                            ["type"] = "community_report",
                            ["reportId"] = report.Id.ToString()
                        });
                }

                if (admin.ReportsEmailEnabled && !string.IsNullOrWhiteSpace(admin.Email))
                {
                    try
                    {
                        await _emailService.SendEmailAsync(
                            toEmail: admin.Email,
                            subject: $"New Community Report #{report.Id}",
                            body: $"{adminSummary}\nLocation: {report.Location}\nDescription: {report.Description}");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to send new report email to admin {AdminEmail} for report {ReportId}",
                            admin.Email, report.Id);
                    }
                }
            }

            var submitterEmail = User.FindFirstValue(ClaimTypes.Email);
            var submitter = report.UserId > 0
                ? await _context.Users
                    .AsNoTracking()
                    .Where(u => !u.IsDisabled && u.Id == report.UserId)
                    .Select(u => new
                    {
                        u.Id,
                        u.Email,
                        u.PushNotificationsEnabled,
                        u.ReportsPushEnabled,
                        u.ReportsEmailEnabled
                    })
                    .FirstOrDefaultAsync()
                : (!string.IsNullOrWhiteSpace(submitterEmail)
                    ? await _context.Users
                        .AsNoTracking()
                        .Where(u => !u.IsDisabled && u.Email == submitterEmail)
                        .Select(u => new
                        {
                            u.Id,
                            u.Email,
                            u.PushNotificationsEnabled,
                            u.ReportsPushEnabled,
                            u.ReportsEmailEnabled
                        })
                        .FirstOrDefaultAsync()
                    : null);

            if (submitter is not null && submitter.Id > 0 &&
                submitter.PushNotificationsEnabled && submitter.ReportsPushEnabled)
            {
                await _pushService.SendToUserAsync(
                    recipientUserId: submitter.Id,
                    title: "Report Submitted",
                    body: $"We received {reportSummary}.",
                    data: new Dictionary<string, string>
                    {
                        ["type"] = "report_submitted",
                        ["reportId"] = report.Id.ToString()
                    });
            }

            var targetSubmitterEmail = !string.IsNullOrWhiteSpace(submitter?.Email)
                ? submitter.Email
                : submitterEmail;
            var canSendSubmitterEmail = submitter is null || submitter.ReportsEmailEnabled;

            if (canSendSubmitterEmail && !string.IsNullOrWhiteSpace(targetSubmitterEmail))
            {
                try
                {
                    await _emailService.SendEmailAsync(
                        toEmail: targetSubmitterEmail,
                        subject: $"Report Submitted (#{report.Id})",
                        body: $"We received {reportSummary} (#{report.Id}).");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send report confirmation email to {SubmitterEmail} for report {ReportId}",
                        targetSubmitterEmail, report.Id);
                }
            }

            // The saved image remains in the database; return its small URL instead of echoing the upload.
            return CreatedAtAction(nameof(GetReport), new { id = report.Id }, WithImageUrl(report));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to submit report");
            return StatusCode(500, "Unable to submit report.");
        }
    }

    [HttpGet("{id:int}/vote")]
    [Authorize]
    public async Task<ActionResult<bool>> HasVoted(int id)
    {
        if (!await _context.Reports.AnyAsync(report => report.Id == id)) return NotFound();
        var email = User.FindFirstValue(ClaimTypes.Email)!;
        return await _context.ReportVotes.AnyAsync(vote => vote.ReportId == id && vote.VoterEmail == email);
    }

    [HttpPost("{id:int}/vote")]
    [Authorize]
    public async Task<IActionResult> AddVote(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var report = await _context.Reports.FindAsync(id);
        if (report is null) return NotFound();
        var email = User.FindFirstValue(ClaimTypes.Email)!;
        if (await _context.ReportVotes.AnyAsync(vote => vote.ReportId == id && vote.VoterEmail == email)) return Conflict();
        _context.ReportVotes.Add(new ReportVote { ReportId = id, VoterEmail = email, DateVotedUtcTicks = DateTime.UtcNow.Ticks });

        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (!await _context.BadgeActivities.AnyAsync(activity =>
                activity.UserId == userId && activity.Kind == BadgeActivityKind.ReportVotedOn && activity.ReportId == id))
        {
            _context.BadgeActivities.Add(new BadgeActivity
            {
                UserId = userId,
                Kind = BadgeActivityKind.ReportVotedOn,
                ReportId = id
            });
        }

        report.Votes++;
        report.LastChangedUtcTicks = DateTime.UtcNow.Ticks;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpDelete("{id:int}/vote")]
    [Authorize]
    public async Task<IActionResult> RemoveVote(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var report = await _context.Reports.FindAsync(id);
        if (report is null) return NotFound();
        var email = User.FindFirstValue(ClaimTypes.Email)!;
        var vote = await _context.ReportVotes.SingleOrDefaultAsync(vote => vote.ReportId == id && vote.VoterEmail == email);
        if (vote is null) return Conflict();
        _context.ReportVotes.Remove(vote);
        report.Votes = Math.Max(0, report.Votes - 1);
        report.LastChangedUtcTicks = DateTime.UtcNow.Ticks;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpGet("{id:int}/history")]
    public async Task<ActionResult<List<ReportStatusChange>>> GetHistory(int id)
    {
        if (!await _context.Reports.AnyAsync(report => report.Id == id)) return NotFound();
        return await _context.ReportStatusChanges.AsNoTracking()
            .Where(change => change.ReportId == id)
            .OrderByDescending(change => change.ChangedAtUtcTicks)
            .Take(50).ToListAsync();
    }

    public sealed record StatusUpdate(string Status);

    [HttpPut("{id:int}/status")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateStatus(int id, StatusUpdate update)
    {
        if (update.Status is not ("Active" or "In Progress" or "Resolved")) return BadRequest();
        var report = await _context.Reports.FindAsync(id);
        if (report is null) return NotFound();
        if (report.Status == update.Status) return Conflict();
        _context.ReportStatusChanges.Add(new ReportStatusChange
        {
            ReportId = id,
            PreviousStatus = report.Status,
            NewStatus = update.Status,
            ChangedByEmail = User.FindFirstValue(ClaimTypes.Email)!,
            ChangedAtUtcTicks = DateTime.UtcNow.Ticks
        });
        report.Status = update.Status;
        report.LastChangedUtcTicks = DateTime.UtcNow.Ticks;
        await _context.SaveChangesAsync();

        if (report.UserId > 0)
        {
            var statusBody = $"Your report '{report.Title}' is now {update.Status}.";
            var owner = await _context.Users
                .AsNoTracking()
                .Where(u => !u.IsDisabled && u.Id == report.UserId)
                .Select(u => new
                {
                    u.Email,
                    u.PushNotificationsEnabled,
                    u.ReportsPushEnabled,
                    u.ReportsEmailEnabled
                })
                .FirstOrDefaultAsync();

            if (owner is not null && owner.PushNotificationsEnabled && owner.ReportsPushEnabled)
            {
                await _pushService.SendToUserAsync(
                    recipientUserId: report.UserId,
                    title: "Report Status Updated",
                    body: statusBody,
                    data: new Dictionary<string, string>
                    {
                        ["type"] = "report_status",
                        ["reportId"] = report.Id.ToString(),
                        ["status"] = update.Status
                    });
            }

            if (owner is not null && owner.ReportsEmailEnabled && !string.IsNullOrWhiteSpace(owner.Email))
            {
                try
                {
                    await _emailService.SendEmailAsync(
                        toEmail: owner.Email,
                        subject: $"Report #{report.Id} Status Updated: {update.Status}",
                        body: statusBody);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send status email to {OwnerEmail} for report {ReportId}",
                        owner.Email, report.Id);
                }
            }
        }

        return NoContent();
    }
}
