using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CommUnity.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/Notifications")]
public sealed class NotificationsController(IConfiguration configuration, ILogger<NotificationsController> logger) : ControllerBase
{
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
