using CommUnity.Api.Data;
using CommUnity.Shared.Models;
using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Microsoft.Extensions.Logging;

namespace CommUnity.Api.Services;

public class PushNotificationService(
    CommUnityDbContext db,
    ILogger<PushNotificationService> logger)
{
    public async Task SendToUserAsync(
        int recipientUserId,
        string title,
        string body,
        Dictionary<string, string>? data = null)
    {
        var recipient = await db.Users.FindAsync(recipientUserId);
        if (recipient == null)
            return;

        string? targetRoute = null;
        if (data != null && data.TryGetValue("route", out var routeVal) && !string.IsNullOrWhiteSpace(routeVal))
        {
            targetRoute = routeVal;
        }

        // Always persist an in-app notification record so it appears in NotificationsPage
        db.AppNotifications.Add(new AppNotification
        {
            UserId = recipientUserId,
            Title = $"🔔 {title}",
            Description = body,
            Timestamp = DateTime.UtcNow,
            IsRead = false,
            TargetRoute = targetRoute
        });
        await db.SaveChangesAsync();

        await SendPushAsync(recipient, title, body, data);
    }

    public async Task SendPushOnlyAsync(
        int recipientUserId,
        string title,
        string body,
        Dictionary<string, string>? data = null)
    {
        var recipient = await db.Users.FindAsync(recipientUserId);
        if (recipient is not null)
            await SendPushAsync(recipient, title, body, data);
    }

    private async Task SendPushAsync(User recipient, string title, string body, Dictionary<string, string>? data)
    {
        if (!recipient.PushNotificationsEnabled || string.IsNullOrWhiteSpace(recipient.FcmToken))
            return;

        if (FirebaseApp.DefaultInstance is null || FirebaseMessaging.DefaultInstance is null)
        {
            logger.LogWarning("Firebase is not initialized; skipped push notification for user {UserId}.", recipient.Id);
            return;
        }

        var message = new FirebaseAdmin.Messaging.Message
        {
            Token = recipient.FcmToken,
            Notification = new Notification
            {
                Title = title,
                Body = body
            },
            Data = data ?? new Dictionary<string, string>(),
            Android = new AndroidConfig
            {
                Priority = Priority.High,
                Notification = new AndroidNotification
                {
                    ChannelId = "community_default"
                }
            }
        };

        try
        {
            await FirebaseMessaging.DefaultInstance.SendAsync(message);
        }
        catch (FirebaseMessagingException ex) when (
            ex.MessagingErrorCode == MessagingErrorCode.Unregistered ||
            ex.MessagingErrorCode == MessagingErrorCode.InvalidArgument)
        {
            recipient.FcmToken = null;
            await db.SaveChangesAsync();
            logger.LogInformation("Cleared invalid FCM token for user {UserId}.", recipient.Id);
        }
        catch (FirebaseMessagingException ex)
        {
            logger.LogWarning(ex, "Transient FCM delivery error for user {UserId} ({ErrorCode}).",
                recipient.Id, ex.MessagingErrorCode);
        }
    }
}
