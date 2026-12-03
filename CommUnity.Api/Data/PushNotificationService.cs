using CommUnity.Api.Data;
using FirebaseAdmin.Messaging;

namespace CommUnity.Api.Services;

public class PushNotificationService(CommUnityDbContext db, ILogger<PushNotificationService> logger)
{
    public async Task SendToUserAsync(
        int recipientUserId,
        string title,
        string body,
        Dictionary<string, string>? data = null)
    {
        var recipient = await db.Users.FindAsync(recipientUserId);
        if (recipient == null ||
            !recipient.PushNotificationsEnabled ||
            string.IsNullOrWhiteSpace(recipient.FcmToken))
            return;

        var messaging = FirebaseMessaging.DefaultInstance;
        if (messaging is null)
        {
            logger.LogWarning("Push notification for user {UserId} was skipped because Firebase is not configured",
                recipientUserId);
            return;
        }

        var message = new Message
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
            await messaging.SendAsync(message);
        }
        catch (FirebaseMessagingException ex) when (
            ex.MessagingErrorCode == MessagingErrorCode.Unregistered ||
            ex.MessagingErrorCode == MessagingErrorCode.InvalidArgument)
        {
            recipient.FcmToken = null;
            await db.SaveChangesAsync();
        }
    }
}