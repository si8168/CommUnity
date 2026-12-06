using System.Net;
using System.Text.Json.Nodes;
using Xunit.Sdk;

namespace CommUnity.Tests;

public sealed partial class ApiWorkflowTests : IAsyncLifetime
{
    private ApiTestClient? _api;
    private readonly List<TestAccount> _accounts = [];
    private ApiTestClient Api => _api ??= ApiTestClient.Create();

    private sealed class TestAccount(string email, string password)
    {
        public string Email { get; } = email;
        public string Password { get; set; } = password;
        public string? Token { get; set; }
        public int UserId { get; set; }
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (_api is null) return;
        var failures = new List<string>();
        foreach (var account in _accounts.AsEnumerable().Reverse())
        {
            try
            {
                var status = account.Token is null ? HttpStatusCode.Unauthorized
                    : (await _api.SendAsync(HttpMethod.Delete, "/api/users/me", token: account.Token)).Status;
                if (status == HttpStatusCode.Unauthorized)
                {
                    var login = await _api.SendAsync(HttpMethod.Post, "/api/auth/login",
                        new { email = account.Email, password = account.Password });
                    if (login.Status != HttpStatusCode.OK)
                    {
                        failures.Add($"{account.Email}: login returned {(int)login.Status}");
                        continue;
                    }
                    status = (await _api.SendAsync(HttpMethod.Delete, "/api/users/me",
                        token: J(login)["token"]!.GetValue<string>())).Status;
                }
                if (status is not (HttpStatusCode.NoContent or HttpStatusCode.NotFound))
                    failures.Add($"{account.Email}: delete returned {(int)status}");
            }
            catch (Exception error)
            {
                failures.Add($"{account.Email}: {error.Message}");
            }
        }
        _api.Dispose();
        Assert.True(failures.Count == 0, "Could not delete test accounts: " + string.Join("; ", failures));
    }

    private async Task<TestAccount> NewAccountAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..14];
        var account = new TestAccount($"test-{suffix}@example.invalid", $"Test-{Guid.NewGuid():N}!");
        await ExpectAsync(HttpMethod.Post, "/api/auth/register", 200,
            new { username = $"Test {suffix}", email = account.Email, password = account.Password });
        _accounts.Add(account);
        var login = J(await ExpectAsync(HttpMethod.Post, "/api/auth/login", 200,
            new { email = account.Email, password = account.Password }));
        account.Token = login["token"]!.GetValue<string>();
        account.UserId = login["user"]!["id"]!.GetValue<int>();
        return account;
    }

    private async Task<ApiResponse> ExpectAsync(HttpMethod method, string path, int expected,
        object? payload = null, string? token = null)
    {
        var response = await Api.SendAsync(method, path, payload, token);
        Assert.True((int)response.Status == expected,
            $"{method} {path}: expected HTTP {expected}, received {(int)response.Status}: {response.Text}");
        return response;
    }

    private static JsonNode J(ApiResponse response) => response.Json
        ?? throw new XunitException($"Expected JSON, received: {response.Text}");

    [SkippableTheory]
    [InlineData("GET", "/api/users/me", null)]
    [InlineData("GET", "/api/users/me/badges", null)]
    [InlineData("GET", "/api/careRequests", null)]
    [InlineData("GET", "/api/volunteerTasks", null)]
    [InlineData("GET", "/api/messages", null)]
    [InlineData("GET", "/api/messages/contacts", null)]
    [InlineData("POST", "/api/rewards", "{\"actionKey\":\"event:event-picnic\",\"isActive\":true,\"requestId\":\"test\"}")]
    [InlineData("POST", "/api/content-reports", "{\"subjectType\":\"Report\",\"subjectId\":1,\"reason\":\"Spam\"}")]
    [InlineData("GET", "/api/admin/users", null)]
    [InlineData("POST", "/api/notifications/register-token", "{\"userId\":1,\"fcmToken\":\"test\"}")]
    public async Task ProtectedRoutesRejectGuests(string method, string path, string? payload)
    {
        await ExpectAsync(new HttpMethod(method), path, 401,
            payload is null ? null : JsonNode.Parse(payload));
    }

    [SkippableFact]
    public async Task PublicReportsAndSync()
    {
        Assert.IsType<JsonArray>(J(await ExpectAsync(HttpMethod.Get, "/api/reports", 200)));
        var snapshot = J(await ExpectAsync(HttpMethod.Get, "/api/reports/sync", 200));
        Assert.True(snapshot["isFullSnapshot"]!.GetValue<bool>());
        Assert.IsType<JsonArray>(snapshot["reports"]);
        Assert.IsType<JsonArray>(snapshot["deletedReportIds"]);
        var cursor = snapshot["cursorUtcTicks"]!.GetValue<long>();
        var delta = J(await ExpectAsync(HttpMethod.Get, $"/api/reports/sync?since={cursor}", 200));
        Assert.False(delta["isFullSnapshot"]!.GetValue<bool>());
    }

    [SkippableFact]
    public async Task ApiExposesAppliedDatabaseVersion()
    {
        var version = J(await ExpectAsync(HttpMethod.Get, "/api/version", 200));
        Assert.True(version["databaseVersion"]!.GetValue<int>() > 0);
        Assert.False(string.IsNullOrEmpty(version["latestMigrationId"]!.GetValue<string>()));
    }

    [SkippableTheory]
    [InlineData("", "valid@example.invalid", "long-enough")]
    [InlineData("A", "not-an-email", "long-enough")]
    [InlineData("A", "valid@example.invalid", "short")]
    public async Task RegistrationValidation(string username, string email, string password)
    {
        await ExpectAsync(HttpMethod.Post, "/api/auth/register", 400,
            new { username, email, password });
    }

    [SkippableFact]
    public async Task AccountLoginProfileAndLogout()
    {
        var account = await NewAccountAsync();
        var token = account.Token!;
        await ExpectAsync(HttpMethod.Post, "/api/auth/register", 409,
            new { username = "Duplicate", email = account.Email, password = account.Password });
        await ExpectAsync(HttpMethod.Post, "/api/auth/login", 401,
            new { email = account.Email, password = "incorrect" });
        var profile = J(await ExpectAsync(HttpMethod.Get, "/api/users/me", 200, token: token));
        Assert.Equal(account.Email, profile["email"]!.GetValue<string>());
        Assert.Equal("Standard", profile["role"]!.GetValue<string>());
        await ExpectAsync(HttpMethod.Put, "/api/users/me", 400, new { username = "x" }, token);
        var updated = J(await ExpectAsync(HttpMethod.Put, "/api/users/me", 200,
            new { username = "  CSharp Test Renamed  " }, token));
        Assert.Equal("CSharp Test Renamed", updated["username"]!.GetValue<string>());
        await ExpectAsync(HttpMethod.Put, "/api/users/me", 400,
            new { newPassword = "another-password", currentPassword = "wrong" }, token);
        var oldPassword = account.Password;
        var newPassword = $"Changed-{Guid.NewGuid():N}!";
        await ExpectAsync(HttpMethod.Put, "/api/users/me", 200,
            new { currentPassword = oldPassword, newPassword }, token);
        account.Password = newPassword;
        await ExpectAsync(HttpMethod.Post, "/api/auth/login", 401,
            new { email = account.Email, password = oldPassword });
        await ExpectAsync(HttpMethod.Post, "/api/auth/logout", 204, token: token);
        await ExpectAsync(HttpMethod.Get, "/api/users/me", 401, token: token);
        account.Token = J(await ExpectAsync(HttpMethod.Post, "/api/auth/login", 200,
            new { email = account.Email, password = account.Password }))["token"]!.GetValue<string>();
    }

    [SkippableFact]
    public async Task NotificationPreferencesAndDeviceToken()
    {
        var account = await NewAccountAsync();
        var token = account.Token!;
        var original = J(await ExpectAsync(HttpMethod.Get, "/api/users/me/notifications", 200, token: token));
        var changed = original.DeepClone();
        changed["messagesEmailEnabled"] = !original["messagesEmailEnabled"]!.GetValue<bool>();
        changed["reportsPushEnabled"] = !original["reportsPushEnabled"]!.GetValue<bool>();
        try
        {
            Assert.True(JsonNode.DeepEquals(changed, J(await ExpectAsync(HttpMethod.Put,
                "/api/users/me/notifications", 200, changed, token))));
            Assert.True(JsonNode.DeepEquals(changed, J(await ExpectAsync(HttpMethod.Get,
                "/api/users/me/notifications", 200, token: token))));
            await ExpectAsync(HttpMethod.Post, "/api/notifications/register-token", 400,
                new { userId = account.UserId, fcmToken = "" }, token);
            var registered = J(await ExpectAsync(HttpMethod.Post, "/api/notifications/register-token", 200,
                new { userId = account.UserId, fcmToken = "csharp-test-device" }, token));
            Assert.True(registered["pushNotificationsEnabled"]!.GetValue<bool>());
            var removed = J(await ExpectAsync(HttpMethod.Post, "/api/notifications/unregister-token", 200,
                new { userId = account.UserId }, token));
            Assert.False(removed["pushNotificationsEnabled"]!.GetValue<bool>());
        }
        finally
        {
            await ExpectAsync(HttpMethod.Put, "/api/users/me/notifications", 200, original, token);
        }
    }
}
