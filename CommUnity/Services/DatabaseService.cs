using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CommUnity.Shared.Models;

namespace CommUnity;

public class DatabaseService
{
    private const string ApiBaseUrl = "https://chargedpi.tail0bd009.ts.net/";
    private const string SessionTokenKey = "session_token";
    private static readonly TimeSpan ListCacheDuration = TimeSpan.FromSeconds(15);
    private readonly object _listCacheLock = new();
    private readonly Dictionary<string, (Task<object> Result, DateTimeOffset ExpiresAt)> _listCache = new();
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
        ClearListCache();
        await SecureStorage.Default.SetAsync(SessionTokenKey, login.Token);
        return login.User;
    }

    public async Task<User?> RestoreSessionAsync()
    {
        var token = await SecureStorage.Default.GetAsync(SessionTokenKey);
        if (string.IsNullOrWhiteSpace(token))
            return null;

        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        ClearListCache();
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
        ClearListCache();
        SecureStorage.Default.Remove(SessionTokenKey);
    }

    private void ClearListCache()
    {
        lock (_listCacheLock) _listCache.Clear();
    }

    private async Task<List<T>> GetCachedListAsync<T>(string route, bool forceRefresh = false)
    {
        Task<object> result;
        lock (_listCacheLock)
        {
            if (forceRefresh || !_listCache.TryGetValue(route, out var entry) ||
                entry.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                result = FetchListAsync<T>(route);
                _listCache[route] = (result, DateTimeOffset.UtcNow + ListCacheDuration);
            }
            else result = entry.Result;
        }

        try { return (List<T>)await result; }
        catch
        {
            lock (_listCacheLock)
                if (_listCache.TryGetValue(route, out var current) && ReferenceEquals(current.Result, result))
                    _listCache.Remove(route);
            throw;
        }
    }

    private async Task<object> FetchListAsync<T>(string route) =>
        await _httpClient.GetFromJsonAsync<List<T>>(route) ?? new List<T>();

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

    public async Task<List<CareRequest>> GetCareRequestsAsync(bool forceRefresh = false) =>
        _httpClient.DefaultRequestHeaders.Authorization is null
            ? new List<CareRequest>()
            : await GetCachedListAsync<CareRequest>("api/CareRequests", forceRefresh);

    public async Task<int> SaveCareRequestAsync(CareRequest careRequest)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/CareRequests", careRequest);
        response.EnsureSuccessStatusCode();
        ClearListCache();
        return 1;
    }

    public async Task<List<VolunteerTask>> GetVolunteerTasksAsync(bool forceRefresh = false) =>
        _httpClient.DefaultRequestHeaders.Authorization is null
            ? new List<VolunteerTask>()
            : await GetCachedListAsync<VolunteerTask>("api/VolunteerTasks", forceRefresh);

    public async Task<int> SaveVolunteerTaskAsync(VolunteerTask task)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/VolunteerTasks", task);
        response.EnsureSuccessStatusCode();
        ClearListCache();
        return 1;
    }

    public async Task<List<Report>> GetReportsAsync(bool forceRefresh = false) =>
        _httpClient.DefaultRequestHeaders.Authorization is null
            ? new List<Report>()
            : await GetCachedListAsync<Report>("api/Reports", forceRefresh);

    public Task<Report?> GetReportAsync(int id) =>
        _httpClient.GetFromJsonAsync<Report>($"api/Reports/{id}");

    public async Task<int> SaveReportAsync(Report report)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/Reports", report);
        response.EnsureSuccessStatusCode();
        ClearListCache();
        return 1;
    }

    public async Task<bool> HasVotedForReportAsync(int reportId, string email) =>
        await _httpClient.GetFromJsonAsync<bool>($"api/Reports/{reportId}/vote");

    public Task<bool> TryAddReportVoteAsync(int reportId, string email) =>
        ChangeReportVoteAsync(reportId, HttpMethod.Post);

    public Task<bool> TryRemoveReportVoteAsync(int reportId, string email) =>
        ChangeReportVoteAsync(reportId, HttpMethod.Delete);

    private async Task<bool> ChangeReportVoteAsync(int reportId, HttpMethod method)
    {
        using var response = await _httpClient.SendAsync(new HttpRequestMessage(method, $"api/Reports/{reportId}/vote"));
        if (response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound) return false;
        response.EnsureSuccessStatusCode();
        ClearListCache();
        return true;
    }

    public Task<bool> IsAdminAsync(string email) => Task.FromResult(UserSession.IsAdmin);

    public async Task<List<ReportStatusChange>> GetReportStatusHistoryAsync(int reportId) =>
        await _httpClient.GetFromJsonAsync<List<ReportStatusChange>>($"api/Reports/{reportId}/history") ?? new();

    public async Task<bool> TryUpdateReportStatusAsync(int reportId, string status, string email)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/Reports/{reportId}/status", new { Status = status });
        if (response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound or HttpStatusCode.Forbidden) return false;
        response.EnsureSuccessStatusCode();
        ClearListCache();
        return true;
    }

    public Task<VolunteerTask?> GetVolunteerTaskAsync(int id) =>
        _httpClient.GetFromJsonAsync<VolunteerTask>($"api/VolunteerTasks/{id}");

    public async Task<bool> TryClaimVolunteerTaskAsync(int id, string email) =>
        await ChangeVolunteerTaskAsync(id, "claim");

    public async Task<bool> TryCompleteVolunteerTaskAsync(int id, string email) =>
        await ChangeVolunteerTaskAsync(id, "complete");

    private async Task<bool> ChangeVolunteerTaskAsync(int id, string action)
    {
        using var response = await _httpClient.PostAsync($"api/VolunteerTasks/{id}/{action}", null);
        if (response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound) return false;
        response.EnsureSuccessStatusCode();
        ClearListCache();
        return true;
    }

    public async Task<List<Message>> GetMessagesAsync(bool forceRefresh = false) =>
        _httpClient.DefaultRequestHeaders.Authorization is null
            ? new List<Message>()
            : await GetCachedListAsync<Message>("api/Messages", forceRefresh);

    public async Task<int> SaveMessageAsync(Message message)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/Messages", message);
        response.EnsureSuccessStatusCode();
        ClearListCache();
        return 1;
    }
}
