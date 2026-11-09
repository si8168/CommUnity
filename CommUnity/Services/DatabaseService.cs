using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CommUnity.Shared.Models;

namespace CommUnity;

public class DatabaseService
{
    private const string ApiBaseUrl = "https://chargedpi.tail0bd009.ts.net/";
    private const string SessionTokenKey = "session_token";
    private readonly HttpClient _httpClient = new()
    {
        BaseAddress = new Uri(ApiBaseUrl),
        Timeout = TimeSpan.FromSeconds(20)
    };

    private sealed record LoginResponse(string Token, User User);

    public async Task<User?> LoginAsync(string email, string password)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/auth/login", new { Email = email, Password = password });
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return null;
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>()
            ?? throw new InvalidOperationException("The API returned an empty login response.");
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        await SecureStorage.Default.SetAsync(SessionTokenKey, login.Token);
        return login.User;
    }

    public async Task<User?> RestoreSessionAsync()
    {
        var token = await SecureStorage.Default.GetAsync(SessionTokenKey);
        if (string.IsNullOrWhiteSpace(token))
            return null;

        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            using var response = await _httpClient.GetAsync("api/Users/me");
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                SignOut();
                return null;
            }
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<User>();
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException)
        {
            return null;
        }
    }

    public async Task<bool> RegisterAsync(string username, string email, string password)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/auth/register", new { Username = username, Email = email, Password = password });
        if (response.StatusCode == HttpStatusCode.Conflict)
            return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task SignOutAsync()
    {
        var token = _httpClient.DefaultRequestHeaders.Authorization;
        SignOut();
        if (token is null)
            return;

        using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/logout");
        request.Headers.Authorization = token;
        try
        {
            using var response = await _httpClient.SendAsync(request);
        }
        catch (HttpRequestException) { }
        catch (TaskCanceledException) { }
    }

    public void SignOut()
    {
        _httpClient.DefaultRequestHeaders.Authorization = null;
        SecureStorage.Default.Remove(SessionTokenKey);
    }

    public async Task<List<AdminUser>> GetAdminUsersAsync() =>
        await _httpClient.GetFromJsonAsync<List<AdminUser>>("api/admin/users") ?? new();

    public async Task SetAdminUserRoleAsync(int id, string role)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/admin/users/{id}/role", new { Role = role });
        response.EnsureSuccessStatusCode();
    }

    public async Task SetAdminUserUsernameAsync(int id, string username)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/admin/users/{id}/username", new { Username = username });
        response.EnsureSuccessStatusCode();
    }

    public async Task SetAdminUserDisabledAsync(int id, bool isDisabled)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/admin/users/{id}/status", new { IsDisabled = isDisabled });
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteAdminUserAsync(int id)
    {
        using var response = await _httpClient.DeleteAsync($"api/admin/users/{id}");
        response.EnsureSuccessStatusCode();
    }

    public async Task<string> ResetAdminUserPasswordAsync(int id)
    {
        using var response = await _httpClient.PutAsync($"api/admin/users/{id}/password", null);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<AdminPasswordResetResult>();
        return result?.TemporaryPassword ?? throw new InvalidOperationException("Password reset returned no temporary password.");
    }

    private sealed record AdminPasswordResetResult(string TemporaryPassword);

    public async Task<List<ContentReportItem>> GetContentReportsAsync() =>
        await _httpClient.GetFromJsonAsync<List<ContentReportItem>>("api/admin/content-reports") ?? new();

    public async Task<List<ModerationHistoryItem>> GetModerationHistoryAsync() =>
        await _httpClient.GetFromJsonAsync<List<ModerationHistoryItem>>("api/admin/history") ?? new();

    public async Task ReviewContentReportAsync(int id, string status, string note)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/admin/content-reports/{id}/review", new { Status = status, Note = note });
        response.EnsureSuccessStatusCode();
    }

    // The report button can call this when content screens are ready to expose it.
    public async Task SubmitContentReportAsync(string subjectType, int subjectId, string reason, string details)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/content-reports", new { SubjectType = subjectType, SubjectId = subjectId, Reason = reason, Details = details });
        response.EnsureSuccessStatusCode();
    }

    public async Task<List<CareRequest>> GetCareRequestsAsync() =>
        _httpClient.DefaultRequestHeaders.Authorization is null
            ? new List<CareRequest>()
            : await _httpClient.GetFromJsonAsync<List<CareRequest>>("api/CareRequests") ?? new List<CareRequest>();

    public async Task<int> SaveCareRequestAsync(CareRequest careRequest)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/CareRequests", careRequest);
        response.EnsureSuccessStatusCode();
        return 1;
    }

    public async Task<List<VolunteerTask>> GetVolunteerTasksAsync() =>
        _httpClient.DefaultRequestHeaders.Authorization is null
            ? new List<VolunteerTask>()
            : await _httpClient.GetFromJsonAsync<List<VolunteerTask>>("api/VolunteerTasks") ?? new List<VolunteerTask>();

    public async Task<int> SaveVolunteerTaskAsync(VolunteerTask task)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/VolunteerTasks", task);
        response.EnsureSuccessStatusCode();
        return 1;
    }

    public async Task<List<Report>> GetReportsAsync() =>
        _httpClient.DefaultRequestHeaders.Authorization is null
            ? new List<Report>()
            : await _httpClient.GetFromJsonAsync<List<Report>>("api/Reports") ?? new List<Report>();

    public async Task<bool> TryRemoveReportVoteAsync(int reportId, string email)
    {
        var voter = NormaliseEmail(email);
        if (reportId <= 0 || voter.Length == 0) return false;
        await Init();
        var removed = false;
        await _database.RunInTransactionAsync(db =>
        {
            if (db.Execute("DELETE FROM ReportVote WHERE ReportId = ? AND VoterEmail = ?", reportId, voter) == 1)
            {
                db.Execute("UPDATE Report SET Votes = MAX(0, Votes - 1) WHERE Id = ?", reportId);
                removed = true;
            }
        });
        return removed;
    }

    public async Task<List<Message>> GetMessagesAsync() =>
        _httpClient.DefaultRequestHeaders.Authorization is null
            ? new List<Message>()
            : await _httpClient.GetFromJsonAsync<List<Message>>("api/Messages") ?? new List<Message>();

    public async Task<int> SaveMessageAsync(Message message)
    private async Task<T> InitAndReturn<T>(Func<Task<T>> action)
        using var response = await _httpClient.PostAsJsonAsync("api/Messages", message);
        response.EnsureSuccessStatusCode();
        return 1;
        return await action();
}
}}}