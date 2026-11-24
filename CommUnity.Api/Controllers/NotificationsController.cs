using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using CommUnity.Api.Data;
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

    private async Task<CommUnity.Shared.Models.User?> ResolveTargetUserAsync(int requestedUserId, CancellationToken cancellationToken)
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
        return Ok(new { user.Id, user.PushNotificationsEnabled });
    }

    [HttpPost("send-email")]
    [EnableRateLimiting("email-test")]
    public async Task<IActionResult> SendTestEmail(CancellationToken cancellationToken)
    {
        // The destination comes from the authenticated session, never from the request body.
        var recipient = User.FindFirstValue(ClaimTypes.Email);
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

        using var message = new MailMessage(fromAddress, recipientAddress)
        {
            Subject = "CommUnity test email",
            Body = "Hello! This is a test email from CommUnity. Your email settings are working."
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