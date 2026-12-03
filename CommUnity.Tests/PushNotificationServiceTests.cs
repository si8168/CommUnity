using CommUnity.Api.Data;
using CommUnity.Api.Services;
using CommUnity.Shared.Models;
using FirebaseAdmin.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CommUnity.Tests;

public sealed class PushNotificationServiceTests
{
    [Fact]
    public async Task MissingFirebaseAppDoesNotFailAfterADeviceTokenWasRegistered()
    {
        Assert.Null(FirebaseMessaging.DefaultInstance);

        var options = new DbContextOptionsBuilder<CommUnityDbContext>()
            .UseSqlServer("Server=localhost;Database=Unused;TrustServerCertificate=True")
            .Options;
        await using var db = new CommUnityDbContext(options);
        var recipient = new User
        {
            Id = 1,
            FcmToken = "registered-device-token",
            PushNotificationsEnabled = true
        };
        db.Users.Attach(recipient);

        var service = new PushNotificationService(db, NullLogger<PushNotificationService>.Instance);
        await service.SendToUserAsync(recipient.Id, "Report submitted", "We received your report.");

        Assert.Equal("registered-device-token", recipient.FcmToken);
    }
}
