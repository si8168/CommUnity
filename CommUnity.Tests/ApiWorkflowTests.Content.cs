using System.Net;
using System.Text.Json.Nodes;
using Xunit.Sdk;

namespace CommUnity.Tests;

public sealed partial class ApiWorkflowTests
{
    [SkippableFact]
    public async Task MessagesContactsReadAndSenderOnlyDelete()
    {
        var sender = await NewAccountAsync();
        var receiver = await NewAccountAsync();
        var outsider = await NewAccountAsync();
        var a = sender.Token!;
        var b = receiver.Token!;
        var contacts = J(await ExpectAsync(HttpMethod.Get, "/api/messages/contacts", 200, token: a)).AsArray();
        Assert.Contains(contacts, contact => contact!["email"]!.GetValue<string>() == receiver.Email);
        await ExpectAsync(HttpMethod.Post, "/api/messages", 400,
            new { receiverEmail = "", content = "Hello" }, a);
        await ExpectAsync(HttpMethod.Post, "/api/messages", 404,
            new { receiverEmail = "missing@example.invalid", content = "Hello" }, a);
        var message = J(await ExpectAsync(HttpMethod.Post, "/api/messages", 201,
            new { receiverEmail = receiver.Email, senderEmail = "forged@example.invalid",
                content = "Hello" }, a));
        var id = message["id"]!.GetValue<int>();
        try
        {
            Assert.Equal(sender.Email, message["senderEmail"]!.GetValue<string>());
            Assert.Equal("Hello", message["content"]!.GetValue<string>());
            Assert.Contains(J(await ExpectAsync(HttpMethod.Get, "/api/notifications", 200, token: b)).AsArray(),
                item => item!["title"]!.GetValue<string>().Contains("New message from", StringComparison.Ordinal)
                    && item["description"]!.GetValue<string>() == "Hello");
            Assert.Contains(J(await ExpectAsync(HttpMethod.Get, "/api/messages", 200, token: b)).AsArray(),
                item => item!["id"]!.GetValue<int>() == id);
            Assert.DoesNotContain(J(await ExpectAsync(HttpMethod.Get, "/api/messages", 200,
                token: outsider.Token)).AsArray(), item => item!["id"]!.GetValue<int>() == id);
            await ExpectAsync(HttpMethod.Delete, $"/api/messages/{id}", 403, token: b);
            await ExpectAsync(HttpMethod.Put, $"/api/messages/read/{Uri.EscapeDataString(sender.Email)}", 204,
                token: b);
            var read = J(await ExpectAsync(HttpMethod.Get, "/api/messages", 200, token: b)).AsArray()
                .Single(item => item!["id"]!.GetValue<int>() == id);
            Assert.True(read!["isRead"]!.GetValue<bool>());
        }
        finally
        {
            await ExpectAsync(HttpMethod.Delete, $"/api/messages/{id}", 204, token: a);
        }
    }

    [SkippableFact]
    public async Task CareRequestCommentsStatusAndOwnership()
    {
        var owner = await NewAccountAsync();
        var other = await NewAccountAsync();
        var a = owner.Token!;
        var b = other.Token!;
        var created = J(await ExpectAsync(HttpMethod.Post, "/api/careRequests", 201,
            new { title = "Help with groceries", description = "Test request", category = "",
                requesterEmail = "forged@example.invalid" }, a));
        var id = created["id"]!.GetValue<int>();
        try
        {
            Assert.Equal("Help with groceries", created["title"]!.GetValue<string>());
            Assert.Equal("General", created["category"]!.GetValue<string>());
            Assert.Equal(owner.Email, created["requesterEmail"]!.GetValue<string>());
            Assert.Equal(id, J(await ExpectAsync(HttpMethod.Get, $"/api/careRequests/{id}", 200,
                token: b))["id"]!.GetValue<int>());
            await ExpectAsync(HttpMethod.Post, $"/api/careRequests/{id}/comments", 400,
                new { body = "  " }, b);
            var comment = J(await ExpectAsync(HttpMethod.Post, $"/api/careRequests/{id}/comments", 201,
                new { body = "  I can help  " }, b));
            Assert.Equal("I can help", comment["body"]!.GetValue<string>());
            Assert.Contains(J(await ExpectAsync(HttpMethod.Get, $"/api/careRequests/{id}/comments", 200,
                token: a)).AsArray(), item => item!["id"]!.GetValue<int>() == comment["id"]!.GetValue<int>());
            await ExpectAsync(HttpMethod.Put, $"/api/careRequests/{id}/status", 400,
                new { status = "Bogus" }, a);
            await ExpectAsync(HttpMethod.Put, $"/api/careRequests/{id}/status", 403,
                new { status = "Resolved" }, b);
            await ExpectAsync(HttpMethod.Delete, $"/api/careRequests/{id}", 403, token: b);
            await ExpectAsync(HttpMethod.Put, $"/api/careRequests/{id}/status", 204,
                new { status = "Resolved" }, a);
            Assert.Equal("Resolved", J(await ExpectAsync(HttpMethod.Get, $"/api/careRequests/{id}", 200,
                token: a))["status"]!.GetValue<string>());
        }
        finally
        {
            await ExpectAsync(HttpMethod.Delete, $"/api/careRequests/{id}", 204, token: a);
        }
    }

    [SkippableFact]
    public async Task ReportVoteHistorySyncAndDelete()
    {
        var owner = await NewAccountAsync();
        var voter = await NewAccountAsync();
        var a = owner.Token!;
        var b = voter.Token!;
        var before = J(await ExpectAsync(HttpMethod.Get, "/api/reports/sync", 200))
            ["cursorUtcTicks"]!.GetValue<long>();
        var report = J(await ExpectAsync(HttpMethod.Post, "/api/reports", 201,
            new { title = "Test pothole", description = "Road damage", category = "Road",
                location = "Test street", latitude = -36.8485, longitude = 174.7633,
                status = "Resolved", votes = 999, userId = voter.UserId }, a));
        var id = report["id"]!.GetValue<int>();
        try
        {
            Assert.Equal(0, report["votes"]!.GetValue<int>());
            Assert.Equal("Active", report["status"]!.GetValue<string>());
            Assert.Equal(owner.UserId, report["userId"]!.GetValue<int>());
            Assert.Equal(id, J(await ExpectAsync(HttpMethod.Get, $"/api/reports/{id}", 200))
                ["id"]!.GetValue<int>());
            Assert.False(J(await ExpectAsync(HttpMethod.Get, $"/api/reports/{id}/vote", 200,
                token: b)).GetValue<bool>());
            await ExpectAsync(HttpMethod.Post, $"/api/reports/{id}/vote", 204, token: b);
            await ExpectAsync(HttpMethod.Post, $"/api/reports/{id}/vote", 409, token: b);
            Assert.True(J(await ExpectAsync(HttpMethod.Get, $"/api/reports/{id}/vote", 200,
                token: b)).GetValue<bool>());
            Assert.Equal(1, J(await ExpectAsync(HttpMethod.Get, $"/api/reports/{id}", 200))
                ["votes"]!.GetValue<int>());
            Assert.Empty(J(await ExpectAsync(HttpMethod.Get, $"/api/reports/{id}/history", 200)).AsArray());
            await ExpectAsync(HttpMethod.Delete, $"/api/reports/{id}", 403, token: b);
            await ExpectAsync(HttpMethod.Delete, $"/api/reports/{id}/vote", 204, token: b);
            await ExpectAsync(HttpMethod.Delete, $"/api/reports/{id}/vote", 409, token: b);
            Assert.Equal(0, J(await ExpectAsync(HttpMethod.Get, $"/api/reports/{id}", 200))
                ["votes"]!.GetValue<int>());
            var delta = J(await ExpectAsync(HttpMethod.Get, $"/api/reports/sync?since={before}", 200));
            Assert.Contains(delta["reports"]!.AsArray(), item => item!["id"]!.GetValue<int>() == id);
        }
        finally
        {
            await ExpectAsync(HttpMethod.Delete, $"/api/reports/{id}", 204, token: a);
        }
        var after = J(await ExpectAsync(HttpMethod.Get, $"/api/reports/sync?since={before}", 200));
        Assert.Contains(after["deletedReportIds"]!.AsArray(), item => item!.GetValue<int>() == id);
    }

    [SkippableFact]
    public async Task ReportImageEndpointServesUploadedImage()
    {
        var token = (await NewAccountAsync()).Token!;
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/lXcAAAAASUVORK5CYII=");
        var report = J(await ExpectAsync(HttpMethod.Post, "/api/reports", 201,
            new { title = "Test image", description = "Test image", category = "Test",
                location = "Test street", latitude = -36.84, longitude = 174.76,
                imageUrl = "data:image/png;base64," + Convert.ToBase64String(png) }, token));
        var id = report["id"]!.GetValue<int>();
        try
        {
            Assert.Equal($"/api/reports/{id}/image",
                new Uri(report["imageUrl"]!.GetValue<string>()).AbsolutePath.ToLowerInvariant());
            Assert.Equal(png, (await ExpectAsync(HttpMethod.Get, $"/api/reports/{id}/image", 200)).Bytes);
        }
        finally
        {
            await ExpectAsync(HttpMethod.Delete, $"/api/reports/{id}", 204, token: token);
        }
    }

    [SkippableFact]
    public async Task BadgesCountActualActivity()
    {
        var sender = await NewAccountAsync();
        var receiver = await NewAccountAsync();
        var token = sender.Token!;
        var start = J(await ExpectAsync(HttpMethod.Get, "/api/users/me/badges", 200, token: token));
        var message = J(await ExpectAsync(HttpMethod.Post, "/api/messages", 201,
            new { receiverEmail = receiver.Email, content = "Badge test" }, token));
        try
        {
            var end = J(await ExpectAsync(HttpMethod.Get, "/api/users/me/badges", 200, token: token));
            Assert.Equal(start["messagesSent"]!.GetValue<int>() + 1, end["messagesSent"]!.GetValue<int>());
        }
        finally
        {
            await ExpectAsync(HttpMethod.Delete, $"/api/messages/{message["id"]!.GetValue<int>()}", 204,
                token: token);
        }
    }

    [SkippableFact]
    public async Task ContentReportingValidationAndAdminGate()
    {
        var token = (await NewAccountAsync()).Token!;
        await ExpectAsync(HttpMethod.Post, "/api/content-reports", 400,
            new { subjectType = "Unknown", subjectId = 1, reason = "Spam" }, token);
        await ExpectAsync(HttpMethod.Post, "/api/content-reports", 400,
            new { subjectType = "Report", subjectId = 0, reason = "Spam" }, token);
        await ExpectAsync(HttpMethod.Get, "/api/admin/users", 403, token: token);
        await ExpectAsync(HttpMethod.Get, "/api/admin/content-reports", 403, token: token);
        await ExpectAsync(HttpMethod.Put, "/api/reports/1/status", 403,
            new { status = "Resolved" }, token);
    }

    [SkippableFact]
    public async Task RewardsRejectInvalidActionsAndRetryIdempotently()
    {
        var token = (await NewAccountAsync()).Token!;
        await ExpectAsync(HttpMethod.Post, "/api/rewards", 400,
            new { actionKey = "unknown", isActive = true, requestId = Guid.NewGuid() }, token);
        var request = new { actionKey = "event:event-picnic", isActive = true, requestId = Guid.NewGuid() };
        var first = J(await ExpectAsync(HttpMethod.Post, "/api/rewards", 200, request, token));
        var replay = J(await ExpectAsync(HttpMethod.Post, "/api/rewards", 200, request, token));
        Assert.Equal(first["pointsBalance"]!.GetValue<int>(), replay["pointsBalance"]!.GetValue<int>());
        Assert.Equal(first["delta"]!.GetValue<int>(), replay["delta"]!.GetValue<int>());
        Assert.True(replay["isActive"]!.GetValue<bool>());
        Assert.False(replay["firstAction"]!.GetValue<bool>());
    }

    [SkippableFact]
    public async Task StandardUserCannotCreateOrClaimVolunteerTasks()
    {
        var token = (await NewAccountAsync()).Token!;
        await ExpectAsync(HttpMethod.Post, "/api/volunteerTasks", 403,
            new { title = "Test task", description = "Test", location = "Auckland" }, token);
        await ExpectAsync(HttpMethod.Post, "/api/volunteerTasks/2147483647/claim", 403, token: token);
    }

    [SkippableFact]
    public async Task VolunteerTaskLifecycle()
    {
        var token = Environment.GetEnvironmentVariable("COMMUNITY_TEST_VOLUNTEER_TOKEN");
        if (string.IsNullOrEmpty(token))
            throw new Xunit.SkipException("Set COMMUNITY_TEST_VOLUNTEER_TOKEN for a Volunteer on the configured API");
        var task = J(await ExpectAsync(HttpMethod.Post, "/api/volunteerTasks", 201,
            new { title = "Test volunteer task", description = "Test", location = "Test street" }, token));
        var id = task["id"]!.GetValue<int>();
        try
        {
            Assert.Equal("Pending", J(await ExpectAsync(HttpMethod.Get, $"/api/volunteerTasks/{id}", 200,
                token: token))["status"]!.GetValue<string>());
            await ExpectAsync(HttpMethod.Post, $"/api/volunteerTasks/{id}/complete", 409, token: token);
            await ExpectAsync(HttpMethod.Post, $"/api/volunteerTasks/{id}/claim", 204, token: token);
            await ExpectAsync(HttpMethod.Post, $"/api/volunteerTasks/{id}/claim", 409, token: token);
            await ExpectAsync(HttpMethod.Post, $"/api/volunteerTasks/{id}/complete", 204, token: token);
            Assert.Equal("Completed", J(await ExpectAsync(HttpMethod.Get, $"/api/volunteerTasks/{id}", 200,
                token: token))["status"]!.GetValue<string>());
        }
        finally
        {
            await ExpectAsync(HttpMethod.Delete, $"/api/volunteerTasks/{id}", 204, token: token);
        }
    }

    [SkippableFact]
    public async Task AdminModerationAndPointsOnTestRecords()
    {
        var admin = Environment.GetEnvironmentVariable("COMMUNITY_TEST_ADMIN_TOKEN");
        if (string.IsNullOrEmpty(admin))
            throw new Xunit.SkipException("Set COMMUNITY_TEST_ADMIN_TOKEN for an Admin on the configured API");
        var owner = await NewAccountAsync();
        var report = J(await ExpectAsync(HttpMethod.Post, "/api/reports", 201,
            new { title = "Test moderation", description = "Test", category = "Road",
                location = "Test street", latitude = -36.84, longitude = 174.76 }, owner.Token));
        var id = report["id"]!.GetValue<int>();
        try
        {
            var users = J(await ExpectAsync(HttpMethod.Get, "/api/admin/users", 200, token: admin)).AsArray();
            Assert.Contains(users, user => user!["id"]!.GetValue<int>() == owner.UserId);
            await ExpectAsync(HttpMethod.Put, $"/api/admin/users/{owner.UserId}/points", 400,
                new { delta = 0, expectedBalance = 0 }, admin);
            var points = J(await ExpectAsync(HttpMethod.Put, $"/api/admin/users/{owner.UserId}/points", 200,
                new { delta = 3, expectedBalance = 0 }, admin));
            Assert.Equal(3, points["pointsBalance"]!.GetValue<int>());
            await ExpectAsync(HttpMethod.Put, $"/api/admin/users/{owner.UserId}/points", 409,
                new { delta = 3, expectedBalance = 0 }, admin);
            await ExpectAsync(HttpMethod.Put, $"/api/admin/users/{owner.UserId}/role", 400,
                new { role = "Unsupported" }, admin);
            await ExpectAsync(HttpMethod.Delete, $"/api/admin/users/{owner.UserId}", 409, token: admin);
            await ExpectAsync(HttpMethod.Put, $"/api/admin/users/{owner.UserId}/username", 204,
                new { username = "Test Moderated" }, admin);
            Assert.Equal("Test Moderated", J(await ExpectAsync(HttpMethod.Get, "/api/users/me", 200,
                token: owner.Token))["username"]!.GetValue<string>());
            await ExpectAsync(HttpMethod.Put, $"/api/reports/{id}/status", 400,
                new { status = "Unknown" }, admin);
            await ExpectAsync(HttpMethod.Put, $"/api/reports/{id}/status", 204,
                new { status = "Resolved" }, admin);
            var history = J(await ExpectAsync(HttpMethod.Get, $"/api/reports/{id}/history", 200)).AsArray();
            Assert.Equal("Resolved", history[0]!["newStatus"]!.GetValue<string>());
            var flagged = J(await ExpectAsync(HttpMethod.Post, "/api/content-reports", 200,
                new { subjectType = "Report", subjectId = id, reason = "Incorrect details",
                    details = "Test moderation" }, owner.Token));
            var flagId = flagged["id"]!.GetValue<int>();
            var flags = J(await ExpectAsync(HttpMethod.Get, "/api/admin/content-reports", 200,
                token: admin)).AsArray();
            Assert.Contains(flags, item => item!["id"]!.GetValue<int>() == flagId);
            await ExpectAsync(HttpMethod.Put, $"/api/admin/content-reports/{flagId}/review", 400,
                new { status = "Dismissed", note = "" }, admin);
            await ExpectAsync(HttpMethod.Put, $"/api/admin/content-reports/{flagId}/review", 204,
                new { status = "Dismissed", note = "Test checked" }, admin);
            await ExpectAsync(HttpMethod.Put, $"/api/admin/content-reports/{flagId}/review", 409,
                new { status = "Dismissed", note = "Already done" }, admin);
            var moderation = J(await ExpectAsync(HttpMethod.Get, "/api/admin/history", 200,
                token: admin)).AsArray();
            Assert.Contains(moderation, item => item!["action"]!.GetValue<string>() == "Username changed"
                && item["target"]!.GetValue<string>() == "Test Moderated");
            Assert.Contains(moderation, item => item!["action"]!.GetValue<string>() == "Report dismissed"
                && item["target"]!.GetValue<string>() == $"Report #{id}");
        }
        finally
        {
            await ExpectAsync(HttpMethod.Delete, $"/api/reports/{id}", 204, token: owner.Token);
        }
    }
}
