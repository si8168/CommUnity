using System.Security.Claims;
using CommUnity.Api.Data;
using CommUnity.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CommUnity.Api.Controllers;

[ApiController]
[Route("api/content-reports")]
[Authorize]
public sealed class ContentReportsController(
    CommUnityDbContext database,
    PushNotificationService pushService,
    EmailService emailService,
    ILogger<ContentReportsController> logger) : ControllerBase
{
    public sealed record CreateReport(string SubjectType, int SubjectId, string Reason, string? Details);

    [HttpPost]
    public async Task<IActionResult> Create(CreateReport request)
    {
        if (request.SubjectId <= 0 || string.IsNullOrWhiteSpace(request.Reason) ||
            request.Reason.Length > 120 || (request.Details?.Length ?? 0) > 2000)
            return BadRequest("Enter a valid content item and reason.");

        var reporterId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var exists = request.SubjectType switch
        {
            "CareRequest" => await database.CareRequests.AnyAsync(item => item.Id == request.SubjectId),
            "VolunteerTask" => await database.VolunteerTasks.AnyAsync(item => item.Id == request.SubjectId),
            "Report" => await database.Reports.AnyAsync(item => item.Id == request.SubjectId),
            "Message" => await database.Messages.AnyAsync(item => item.Id == request.SubjectId &&
                (item.SenderEmail == User.FindFirstValue(ClaimTypes.Email) ||
                 item.ReceiverEmail == User.FindFirstValue(ClaimTypes.Email))),
            "User" => await database.Users.AnyAsync(item => item.Id == request.SubjectId),
            _ => false
        };
        if (!exists) return BadRequest("That content item is not available to report.");

        var report = new ReportedContent
        {
            ReporterUserId = reporterId,
            SubjectType = request.SubjectType,
            SubjectId = request.SubjectId,
            Reason = request.Reason.Trim(),
            Details = request.Details?.Trim() ?? string.Empty
        };
        database.ReportedContent.Add(report);
        await database.SaveChangesAsync();

        var admins = await database.Users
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

        var subject = $"Content Flagged for Review: {request.SubjectType} #{request.SubjectId}";
        var body = $"{request.SubjectType} #{request.SubjectId} was reported.\nReason: {report.Reason}" +
                   (string.IsNullOrWhiteSpace(report.Details) ? string.Empty : $"\nDetails: {report.Details}");

        foreach (var admin in admins)
        {
            if (admin.PushNotificationsEnabled && admin.ReportsPushEnabled)
            {
                await pushService.SendToUserAsync(
                    recipientUserId: admin.Id,
                    title: "Content Flagged for Review",
                    body: $"{request.SubjectType} #{request.SubjectId} reported: {request.Reason}",
                    data: new Dictionary<string, string>
                    {
                        ["type"] = "content_report",
                        ["contentReportId"] = report.Id.ToString(),
                        ["subjectType"] = request.SubjectType,
                        ["subjectId"] = request.SubjectId.ToString()
                    });
            }

            if (admin.ReportsEmailEnabled && !string.IsNullOrWhiteSpace(admin.Email))
            {
                try
                {
                    await emailService.SendEmailAsync(admin.Email, subject, body);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Failed to send content report email to {AdminEmail} for report {ReportId}",
                        admin.Email, report.Id);
                }
            }
        }

        return Ok(new { report.Id, report.Status });
    }
}