using System.Net;
using System.Net.Mail;

namespace CommUnity.Api.Data;

public sealed class EmailService(IConfiguration configuration, ILogger<EmailService> logger)
{
    private static readonly string[] BlockedRecipientSuffixes =
    [
        "@example.com",
        "@example.org",
        "@example.net",
        "@example.edu",
        "@test.com",
        "@test.local",
        ".local",
        ".invalid",
        ".localhost"
    ];

    public bool IsConfigured(out string? fromAddress)
    {
        fromAddress = null;

        var host = configuration["Smtp:Host"];
        var username = configuration["Smtp:Username"];
        var password = configuration["Smtp:Password"];
        var from = configuration["Smtp:FromAddress"];
        var portText = configuration["Smtp:Port"];

        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(from) ||
            !MailAddress.TryCreate(from, out var parsedFrom) ||
            !int.TryParse(portText, out var port) ||
            port is < 1 or > 65535)
        {
            return false;
        }

        fromAddress = parsedFrom.Address;
        return true;
    }

    public async Task<bool> SendEmailAsync(
        string toEmail,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(toEmail) || !MailAddress.TryCreate(toEmail.Trim(), out var recipientAddress))
        {
            logger.LogWarning("Skipped sending email '{Subject}' because recipient address '{Recipient}' is invalid.",
                subject, toEmail);
            return false;
        }

        if (!CanAttemptDelivery(recipientAddress.Address))
        {
            logger.LogInformation("Skipped sending email '{Subject}' to non-deliverable/test recipient '{Recipient}'.",
                subject, recipientAddress.Address);
            return false;
        }

        var host = configuration["Smtp:Host"];
        var username = configuration["Smtp:Username"];
        var password = configuration["Smtp:Password"];
        var from = configuration["Smtp:FromAddress"];
        var portText = configuration["Smtp:Port"];

        if (string.IsNullOrWhiteSpace(host) ||
            string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(from) ||
            !MailAddress.TryCreate(from, out var fromAddress) ||
            !int.TryParse(portText, out var port) ||
            port is < 1 or > 65535)
        {
            logger.LogWarning("Skipped sending email '{Subject}' to {Recipient}: SMTP settings are missing or invalid.",
                subject, recipientAddress.Address);
            return false;
        }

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
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Email delivery '{Subject}' to {Recipient} timed out.",
                subject, recipientAddress.Address);
            return false;
        }
        catch (Exception exception) when (exception is SmtpException or InvalidOperationException)
        {
            logger.LogError(exception, "Email delivery '{Subject}' to {Recipient} failed.",
                subject, recipientAddress.Address);
            return false;
        }
    }

    private static bool CanAttemptDelivery(string address)
    {
        var normalized = address.Trim().ToLowerInvariant();
        var atIndex = normalized.IndexOf('@');
        if (atIndex <= 0 || atIndex == normalized.Length - 1)
        {
            return false;
        }

        var domain = normalized[(atIndex + 1)..];
        if (!domain.Contains('.'))
        {
            return false;
        }

        return !BlockedRecipientSuffixes.Any(suffix => normalized.EndsWith(suffix, StringComparison.Ordinal));
    }
}