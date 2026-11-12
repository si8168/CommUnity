using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CommUnity.Shared.Models;

namespace CommUnity;

public class DatabaseService
{
    private const string ApiBaseUrl = "https://chargedpi.tail0bd009.ts.net/";
    private const string SessionTokenKey = "session_token";
    private static readonly TimeSpan ListCacheDuration = TimeSpan.FromMinutes(2);
    private readonly object _listCacheLock = new();
    private readonly Dictionary<string, (Task<object> Result, DateTimeOffset ExpiresAt)> _listCache = new();
    private int _dataVersion;
    public int DataVersion => Volatile.Read(ref _dataVersion);

    private static string ReportsCachePath =>
        Path.Combine(FileSystem.AppDataDirectory, "reports_cache.json");

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new SafeDoubleConverter() }
    };

    private readonly HttpClient _httpClient = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromSeconds(30),
        ConnectTimeout = TimeSpan.FromSeconds(15)
    })
    {
        BaseAddress = new Uri(ApiBaseUrl),
        Timeout = TimeSpan.FromSeconds(60)
    };

    private sealed record LoginResponse(string Token, User User);

    public async Task<User?> LoginAsync(string email, string password)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/auth/login", new { Email = email, Password = password });
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return null;
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(_jsonOptions)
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
            return await response.Content.ReadFromJsonAsync<User>(_jsonOptions);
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
        Interlocked.Increment(ref _dataVersion);
    }

    public void PrefetchNavigationData(bool isAdmin) =>
        _ = Task.Run(() => PrefetchNavigationDataAsync(isAdmin));

    private async Task PrefetchNavigationDataAsync(bool isAdmin)
    {
        var requests = new List<Task>
        {
            GetCareRequestsAsync(), GetVolunteerTasksAsync(), GetReportsAsync(), GetMessagesAsync()
        };
        if (isAdmin)
        {
            requests.Add(GetAdminUsersAsync());
            requests.Add(GetContentReportsAsync());
            requests.Add(GetModerationHistoryAsync());
        }
        try { await Task.WhenAll(requests); }
        catch { /* Pages can retry or fall back to local cache. */ }
    }

    private async Task<List<T>> GetCachedListAsync<T>(string route, bool forceRefresh = false, TimeSpan? duration = null)
    {
        Task<object> result;
        lock (_listCacheLock)
        {
            if (forceRefresh || !_listCache.TryGetValue(route, out var entry) ||
                entry.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                result = FetchListWithRetryAsync<T>(route);
                _listCache[route] = (result, DateTimeOffset.UtcNow + (duration ?? ListCacheDuration));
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

    private async Task<object> FetchListWithRetryAsync<T>(string route)
    {
        Exception? lastError = null;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                return await _httpClient.GetFromJsonAsync<List<T>>(route, _jsonOptions) ?? new List<T>();
            }
            catch (Exception ex) when (attempt == 0 && (ex is HttpRequestException or IOException))
            {
                lastError = ex;
                await Task.Delay(400);
            }
        }
        throw lastError!;
    }

    public Task<List<AdminUser>> GetAdminUsersAsync(bool forceRefresh = false) =>
        GetCachedListAsync<AdminUser>("api/admin/users", forceRefresh);

    public async Task SetAdminUserRoleAsync(int id, string role)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/admin/users/{id}/role", new { Role = role });
        response.EnsureSuccessStatusCode();
        ClearListCache();
    }

    public async Task SetAdminUserUsernameAsync(int id, string username)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/admin/users/{id}/username", new { Username = username });
        response.EnsureSuccessStatusCode();
        ClearListCache();
    }

    public async Task SetAdminUserDisabledAsync(int id, bool isDisabled)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/admin/users/{id}/status", new { IsDisabled = isDisabled });
        response.EnsureSuccessStatusCode();
        ClearListCache();
    }

    public async Task DeleteAdminUserAsync(int id)
    {
        using var response = await _httpClient.DeleteAsync($"api/admin/users/{id}");
        response.EnsureSuccessStatusCode();
        ClearListCache();
    }

    public async Task<string> ResetAdminUserPasswordAsync(int id)
    {
        using var response = await _httpClient.PutAsync($"api/admin/users/{id}/password", null);
        response.EnsureSuccessStatusCode();
        ClearListCache();
        var result = await response.Content.ReadFromJsonAsync<AdminPasswordResetResult>(_jsonOptions);
        return result?.TemporaryPassword ?? throw new InvalidOperationException("Password reset returned no temporary password.");
    }

    private sealed record AdminPasswordResetResult(string TemporaryPassword);

    public Task<List<ContentReportItem>> GetContentReportsAsync(bool forceRefresh = false) =>
        GetCachedListAsync<ContentReportItem>("api/admin/content-reports", forceRefresh);

    public Task<List<ModerationHistoryItem>> GetModerationHistoryAsync(bool forceRefresh = false) =>
        GetCachedListAsync<ModerationHistoryItem>("api/admin/history", forceRefresh);

    public async Task ReviewContentReportAsync(int id, string status, string note)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/admin/content-reports/{id}/review", new { Status = status, Note = note });
        response.EnsureSuccessStatusCode();
        ClearListCache();
    }

    public async Task SubmitContentReportAsync(string subjectType, int subjectId, string reason, string details)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/content-reports", new { SubjectType = subjectType, SubjectId = subjectId, Reason = reason, Details = details });
        response.EnsureSuccessStatusCode();
        ClearListCache();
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

    public async Task<List<Report>> GetReportsAsync(bool forceRefresh = false)
    {
        try
        {
            var reports = await GetCachedListAsync<Report>("api/Reports", forceRefresh);
            await SaveLocalReportsCacheAsync(reports);
            return reports;
        }
        catch (Exception)
        {
            var cached = await LoadLocalReportsCacheAsync();
            if (cached.Count > 0)
                return cached;
            throw;
        }
    }

    public Task<Report?> GetReportAsync(int id) =>
        _httpClient.GetFromJsonAsync<Report>($"api/Reports/{id}", _jsonOptions);

    public async Task<int> SaveReportAsync(Report report)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/Reports", report);
        response.EnsureSuccessStatusCode();
        ClearListCache();

        Report saved = report;
        try
        {
            saved = await response.Content.ReadFromJsonAsync<Report>(_jsonOptions) ?? report;
        }
        catch { /* Keep submitted report object if response body is empty */ }

        var cached = await LoadLocalReportsCacheAsync();
        if (saved.Id > 0)
            cached.RemoveAll(r => r.Id == saved.Id);
        cached.Insert(0, saved);
        await SaveLocalReportsCacheAsync(cached);

        return saved.Id > 0 ? saved.Id : 1;
    }

    private static async Task SaveLocalReportsCacheAsync(List<Report> reports)
    {
        try
        {
            var json = JsonSerializer.Serialize(reports, _jsonOptions);
            await File.WriteAllTextAsync(ReportsCachePath, json);
        }
        catch { /* Ignore local disk write errors */ }
    }

    private static async Task<List<Report>> LoadLocalReportsCacheAsync()
    {
        try
        {
            if (!File.Exists(ReportsCachePath))
                return new List<Report>();
            var json = await File.ReadAllTextAsync(ReportsCachePath);
            return JsonSerializer.Deserialize<List<Report>>(json, _jsonOptions) ?? new List<Report>();
        }
        catch
        {
            return new List<Report>();
        }
    }

    public async Task<bool> HasVotedForReportAsync(int reportId, string email) =>
        await _httpClient.GetFromJsonAsync<bool>($"api/Reports/{reportId}/vote", _jsonOptions);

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
        await _httpClient.GetFromJsonAsync<List<ReportStatusChange>>($"api/Reports/{reportId}/history", _jsonOptions) ?? new();

    public async Task<bool> TryUpdateReportStatusAsync(int reportId, string status, string email)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/Reports/{reportId}/status", new { Status = status });
        if (response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound or HttpStatusCode.Forbidden) return false;
        response.EnsureSuccessStatusCode();
        ClearListCache();
        return true;
    }

    public Task<VolunteerTask?> GetVolunteerTaskAsync(int id) =>
        _httpClient.GetFromJsonAsync<VolunteerTask>($"api/VolunteerTasks/{id}", _jsonOptions);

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
            : await GetCachedListAsync<Message>("api/Messages", forceRefresh, TimeSpan.FromSeconds(10));

    public async Task<int> SaveMessageAsync(Message message)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/Messages", message);
        response.EnsureSuccessStatusCode();
        ClearListCache();
        return 1;
    }

    private sealed class SafeDoubleConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
                return 0d;

            if (reader.TokenType == JsonTokenType.Number)
                return reader.GetDouble();

            if (reader.TokenType == JsonTokenType.String)
            {
                var str = reader.GetString();
                if (double.TryParse(str, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                    return parsed;
                return 0d;
            }

            reader.Skip();
            return 0d;
        }

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options) =>
            writer.WriteNumberValue(value);
    }
}