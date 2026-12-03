using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using CommUnity.Api.Data;
using CommUnity.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CommUnity.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class NotificationsController(
    CommUnityDbContext dbContext,
    IConfiguration configuration,
    ILogger<NotificationsController> logger) : ControllerBase
{
    public sealed record RegisterTokenRequest(int UserId, string FcmToken, string? Platform = null);

    public sealed record UnregisterTokenRequest(int UserId, string? FcmToken = null);

    private async Task<User?> ResolveTargetUserAsync(int requestedUserId, CancellationToken cancellationToken)
    {
        var currentUserIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var currentEmailClaim = User.FindFirstValue(ClaimTypes.Email);

        if (int.TryParse(currentUserIdClaim, out var authUserId) && authUserId > 0)
            return await dbContext.Users.FirstOrDefaultAsync(u => u.Id == authUserId, cancellationToken);

        if (!string.IsNullOrWhiteSpace(currentEmailClaim))
            return await dbContext.Users.FirstOrDefaultAsync(u => u.Email == currentEmailClaim, cancellationToken);

        if (requestedUserId > 0)
            return await dbContext.Users.FirstOrDefaultAsync(u => u.Id == requestedUserId, cancellationToken);

        return null;
    }

    [HttpGet]
    public async Task<ActionResult<List<AppNotification>>> GetNotifications(CancellationToken cancellationToken)
    {
        var user = await ResolveTargetUserAsync(0, cancellationToken);
        if (user is null)
            return Unauthorized();

        var items = await dbContext.AppNotifications
            .Where(n => n.UserId == user.Id)
            .OrderByDescending(n => n.Timestamp)
            .Take(100)
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> MarkNotificationRead(int id, CancellationToken cancellationToken)
    {
        var user = await ResolveTargetUserAsync(0, cancellationToken);
        if (user is null)
            return Unauthorized();

        var notification = await dbContext.AppNotifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == user.Id, cancellationToken);

        if (notification is null)
            return NotFound();

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
    }

    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllNotificationsRead(CancellationToken cancellationToken)
    {
        var user = await ResolveTargetUserAsync(0, cancellationToken);
        if (user is null)
            return Unauthorized();

        var unread = await dbContext.AppNotifications
            .Where(n => n.UserId == user.Id && !n.IsRead)
            .ToListAsync(cancellationToken);

        if (unread.Count > 0)
        {
            foreach (var item in unread)
                item.IsRead = true;

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
    }

    [HttpPost("register-token")]
    public async Task<IActionResult> RegisterToken([FromBody] RegisterTokenRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.FcmToken))
            return BadRequest("FCM token is required.");

        var user = await ResolveTargetUserAsync(request.UserId, cancellationToken);
        if (user is null)
            return NotFound();

        user.FcmToken = request.FcmToken.Trim();
        user.PushNotificationsEnabled = true;

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Registered FCM token for user {UserId} ({Platform})", user.Id, request.Platform ?? "Unknown");
        return Ok(new { user.Id, user.PushNotificationsEnabled });
    }

    [HttpPost("unregister-token")]
    public async Task<IActionResult> UnregisterToken([FromBody] UnregisterTokenRequest request, CancellationToken cancellationToken)
    {
        var user = await ResolveTargetUserAsync(request.UserId, cancellationToken);
        if (user is null)
            return NotFound();

        user.PushNotificationsEnabled = false;
        user.FcmToken = null;

        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Unregistered FCM token for user {UserId}", user.Id);
        return Ok(new { user.Id, user.PushNotificationsEnabled });
    }

    [HttpPost("send-email")]
    [EnableRateLimiting("email-test")]
    public async Task<IActionResult> SendTestEmail(CancellationToken cancellationToken)
    {
        var user = await ResolveTargetUserAsync(0, cancellationToken);
        var recipient = user?.Email ?? User.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(recipient) || !MailAddress.TryCreate(recipient, out var recipientAddress))
            return Unauthorized();

        var host = configuration["Smtp:Host"];
        var username = configuration["Smtp:Username"];
        var password = configuration["Smtp:Password"];
        var from = configuration["Smtp:FromAddress"];
        var portText = configuration["Smtp:Port"];
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(from) ||
            !MailAddress.TryCreate(from, out var fromAddress) ||
            !int.TryParse(portText, out var port) || port is < 1 or > 65535)
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                "Server SMTP settings are missing or invalid.");

        const string subject = "CommUnity test email";
        const string body = "Hello! This is a test email from CommUnity. Your email settings are working.";

        using var message = new MailMessage(fromAddress, recipientAddress)
        {
            Subject = subject,
            Body = body
        };
        using var client = new SmtpClient(host, port)
        {
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(username, password),
            Timeout = 15000
        };

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            await client.SendMailAsync(message, timeout.Token);

            if (user is not null)
            {
                dbContext.AppNotifications.Add(new AppNotification
                {
                    UserId = user.Id,
                    Title = $"✉️ Email: {subject}",
                    Description = $"Sent to {recipientAddress.Address} — {body}",
                    Timestamp = DateTime.UtcNow,
                    IsRead = false,
                    TargetRoute = null
                });
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            return NoContent();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Test email delivery timed out for user {UserId}",
                User.FindFirstValue(ClaimTypes.NameIdentifier));
            return StatusCode(StatusCodes.Status502BadGateway, "SMTP delivery timed out.");
        }
        catch (Exception exception) when (exception is SmtpException or InvalidOperationException)
        {
            logger.LogError(exception, "Test email delivery failed for user {UserId}",
                User.FindFirstValue(ClaimTypes.NameIdentifier));
            return StatusCode(StatusCodes.Status502BadGateway,
                "SMTP delivery failed. Check the server logs and SMTP provider settings.");
        }
    }
}