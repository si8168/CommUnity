using CommUnity.Helpers;
using CommUnity.Services;
using CommUnity.Shared.Models;
using Microsoft.Maui.Devices.Sensors;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CommUnity;

public class DatabaseService
{
    private const string SessionTokenKey = "session_token";
    private static readonly TimeSpan ListCacheDuration = TimeSpan.FromMinutes(5);
    private const double ReportsCacheRadiusKilometers = 20;
    private const int MaxCachedReports = 250;
    private const int MaxReportsCacheBytes = 2 * 1024 * 1024;
    private const int MaxReportsCacheReadBytes = 16 * 1024 * 1024;
    private const int ReportsCacheVersion = 1;
    private readonly LocationService _locationService;
    private readonly object _listCacheLock = new();
    private readonly Dictionary<string, (Task<object> Result, DateTimeOffset ExpiresAt)> _listCache = new();
    private readonly SemaphoreSlim _reportsLoadGate = new(1, 1);
    private readonly SemaphoreSlim _reportsSyncGate = new(1, 1);
    private volatile ReportsCacheDocument? _reportsCache;
    private volatile bool _reportsLoadedFromServerThisSession;
    private DateTimeOffset _reportsLastChecked;
    private DateTimeOffset _reportsLastAttemptFinishedAt;
    private int _reportsMutationVersion;
    private int _reportsVersion;
    public int ReportsVersion => Volatile.Read(ref _reportsVersion);
    public bool ReportsRefreshFailed { get; private set; }
    private int _dataVersion;
    public int DataVersion => Volatile.Read(ref _dataVersion);

    private static string ReportsCachePath =>
        Path.Combine(FileSystem.AppDataDirectory, "reports_cache.json");

    private sealed class ReportsCacheDocument
    {
        public int Version { get; set; }
        public List<Report> Reports { get; set; } = new();
        public long CursorUtcTicks { get; set; }
        public long LastFullRefreshUtcTicks { get; set; }
    }

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new SafeDoubleConverter() }
    };

    private readonly HttpClient _httpClient = new(new SocketsHttpHandler
    {
        UseProxy = false,
        PooledConnectionLifetime = TimeSpan.FromSeconds(30),
        ConnectTimeout = TimeSpan.FromSeconds(15)
    })
    {
        BaseAddress = new Uri(ApiConfiguration.BaseUrl),
        Timeout = TimeSpan.FromSeconds(60)
    };

    private sealed record LoginResponse(string Token, User User);

    public bool HasAuthenticatedSession => _httpClient.DefaultRequestHeaders.Authorization is not null;

    public DatabaseService(LocationService locationService)
    {
        _locationService = locationService;
    }

    public async Task<string?> GetServerVersionAsync(CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var response = await _httpClient.GetAsync("api/version", timeout.Token);
            if (!response.IsSuccessStatusCode)
                return null;
            var result = await response.Content.ReadFromJsonAsync<ServerVersionResponse>(_jsonOptions, timeout.Token);
            return result?.DatabaseVersion?.ToString(CultureInfo.InvariantCulture)
                ?? (string.IsNullOrWhiteSpace(result?.Version) ? null : result.Version);
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) { return null; }
        catch (JsonException) { return null; }
    }

    private sealed record ServerVersionResponse(string? Version, int? DatabaseVersion);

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

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var request = new HttpRequestMessage(HttpMethod.Get, "api/Users/me");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await _httpClient.SendAsync(request, timeout.Token);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                SignOut();
                return null;
            }
            response.EnsureSuccessStatusCode();
            var user = await response.Content.ReadFromJsonAsync<User>(_jsonOptions, timeout.Token);
            if (user is null)
                return null;
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            ClearListCache();
            return user;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task<User?> UpdateProfileAsync(string? username, string? currentPassword = null, string? newPassword = null)
    {
        using var response = await _httpClient.PutAsJsonAsync("api/Users/me", new
        {
            Username = username,
            CurrentPassword = currentPassword,
            NewPassword = newPassword
        });

        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new InvalidOperationException("That username is already taken.");

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var err = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(err) ? "Invalid profile update." : err.Trim('"'));
        }

        response.EnsureSuccessStatusCode();
        ClearListCache();
        return await response.Content.ReadFromJsonAsync<User>(_jsonOptions);
    }

    internal async Task<ProfileBadgeCounts> GetProfileBadgeCountsAsync() =>
        await _httpClient.GetFromJsonAsync<ProfileBadgeCounts>("api/Users/me/badges", _jsonOptions)
        ?? throw new JsonException("The API returned empty badge progress.");

    internal sealed record ProfileBadgeCounts(
        int MessagesSent,
        int ReportsSubmitted,
        int CareRequestsPosted,
        int VolunteerTasksPosted,
        int ReportsVotedOn);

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

    public async Task DeleteAccountAsync()
    {
        using var response = await _httpClient.DeleteAsync("api/Users/me");
        response.EnsureSuccessStatusCode();
        SignOut();
        Preferences.Remove("CurrentFcmToken");
    }

    public void SignOut()
    {
        _httpClient.DefaultRequestHeaders.Authorization = null;
        ClearListCache();
        SecureStorage.Default.Remove(SessionTokenKey);
        _reportsCache = new ReportsCacheDocument();
        _reportsLoadedFromServerThisSession = false;
        _reportsLastChecked = DateTimeOffset.MinValue;
        DeleteReportsCacheFile();
    }

    private void ClearListCache()
    {
        lock (_listCacheLock) _listCache.Clear();
        Interlocked.Increment(ref _dataVersion);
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

    private sealed record PointsBalanceResponse(int PointsBalance);
    public sealed record RewardResult(int PointsBalance, int Delta, bool IsActive, bool FirstAction);

    public async Task<int> GetMyPointsAsync()
    {
        var user = await _httpClient.GetFromJsonAsync<User>("api/Users/me", _jsonOptions)
            ?? throw new JsonException("The API returned an empty user profile.");
        return user.PointsBalance;
    }

    public async Task<RewardResult> ApplyRewardAsync(string actionKey, bool isActive, Guid requestId)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/rewards", new
        {
            ActionKey = actionKey,
            IsActive = isActive,
            RequestId = requestId
        });

        if (!response.IsSuccessStatusCode)
        {
            var body = string.Empty;
            try { body = await response.Content.ReadAsStringAsync(); } catch { }
            System.Diagnostics.Debug.WriteLine(
                $"[ApplyRewardAsync {(int)response.StatusCode}] ActionKey={actionKey} | Body={body}");
            response.EnsureSuccessStatusCode();
        }

        return await response.Content.ReadFromJsonAsync<RewardResult>(_jsonOptions)
            ?? throw new JsonException("The API returned no reward result.");
    }

    public async Task<int> AdjustAdminUserPointsAsync(int id, int delta, int expectedBalance)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/admin/users/{id}/points", new
        {
            Delta = delta,
            ExpectedBalance = expectedBalance
        });
        response.EnsureSuccessStatusCode();
        ClearListCache();
        var result = await response.Content.ReadFromJsonAsync<PointsBalanceResponse>(_jsonOptions);
        return result?.PointsBalance ?? throw new JsonException("The API returned no points balance.");
    }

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
        var payloadJson = JsonSerializer.Serialize(careRequest, _jsonOptions);
        using var response = await _httpClient.PostAsJsonAsync("api/CareRequests", careRequest, _jsonOptions);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = string.Empty;
            try
            {
                errorBody = await response.Content.ReadAsStringAsync();
            }
            catch
            {
                // Ignore secondary read failures when inspecting error body
            }

            var statusCode = (int)response.StatusCode;
            System.Diagnostics.Debug.WriteLine(
                $"[SaveCareRequestAsync] HTTP {statusCode} ({response.ReasonPhrase}) | Payload: {payloadJson} | Response: {errorBody}");

            var detail = string.IsNullOrWhiteSpace(errorBody)
                ? $"Server returned {statusCode} ({response.ReasonPhrase})."
                : $"Server returned {statusCode} ({response.ReasonPhrase}): {errorBody}";

            throw new HttpRequestException(detail, null, response.StatusCode);
        }

        ClearListCache();
        return 1;
    }

    public async Task DeleteCareRequestAsync(int id)
    {
        using var response = await _httpClient.DeleteAsync($"api/CareRequests/{id}");
        response.EnsureSuccessStatusCode();
        ClearListCache();
    }

    public async Task<CareRequest?> GetCareRequestAsync(int id) =>
        await _httpClient.GetFromJsonAsync<CareRequest>($"api/CareRequests/{id}", _jsonOptions);

    public async Task<List<CareRequestComment>> GetCareRequestCommentsAsync(int id) =>
        await _httpClient.GetFromJsonAsync<List<CareRequestComment>>($"api/CareRequests/{id}/comments", _jsonOptions)
            ?? new List<CareRequestComment>();

    public async Task AddCareRequestCommentAsync(int id, string body)
    {
        using var response = await _httpClient.PostAsJsonAsync($"api/CareRequests/{id}/comments", new { Body = body });
        response.EnsureSuccessStatusCode();
    }

    public async Task SetCareRequestStatusAsync(int id, string status)
    {
        using var response = await _httpClient.PutAsJsonAsync($"api/CareRequests/{id}/status", new { Status = status });
        response.EnsureSuccessStatusCode();
        ClearListCache();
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

    public async Task DeleteVolunteerTaskAsync(int id)
    {
        using var response = await _httpClient.DeleteAsync($"api/VolunteerTasks/{id}");
        response.EnsureSuccessStatusCode();
        ClearListCache();
    }

    public async Task<List<Report>> GetCachedReportsAsync()
    {
        await EnsureReportsCacheLoadedAsync();
        return _reportsCache!.Reports.ToList();
    }

    public async Task<List<Report>> GetNearbyCachedReportsAsync()
    {
        await EnsureReportsCacheLoadedAsync();
        var location = await _locationService.GetRecentLocationForCacheAsync();
        return location is null
            ? new List<Report>()
            : BuildNearbyCacheDocument(_reportsCache!, location).Reports;
    }

    public async Task<int?> SaveNearbyReportsAsync()
    {
        await EnsureReportsCacheLoadedAsync();
        await _reportsSyncGate.WaitAsync();
        try
        {
            return await SaveReportsCacheAsync(_reportsCache!);
        }
        finally
        {
            _reportsSyncGate.Release();
        }
    }

    public async Task<List<Report>> GetReportsAsync(bool forceRefresh = false,
        CancellationToken cancellationToken = default, bool requireServerData = false)
    {
        var requestedAt = DateTimeOffset.UtcNow;
        await EnsureReportsCacheLoadedAsync();
        await _reportsSyncGate.WaitAsync(cancellationToken);
        try
        {
            if (requireServerData && ReportsRefreshFailed &&
                _reportsLastAttemptFinishedAt >= requestedAt)
                throw new HttpRequestException("The reports API is unavailable.");

            if (requireServerData && _reportsLoadedFromServerThisSession &&
                !ReportsRefreshFailed &&
                ((!forceRefresh && DateTimeOffset.UtcNow - _reportsLastChecked < ListCacheDuration) ||
                 _reportsLastChecked >= requestedAt))
                return _reportsCache!.Reports.ToList();

            if (!forceRefresh && !requireServerData &&
                (!ReportsRefreshFailed || _reportsCache!.Reports.Count > 0) &&
                DateTimeOffset.UtcNow - _reportsLastChecked < ListCacheDuration)
                return _reportsCache!.Reports.ToList();

            var mutationVersion = Volatile.Read(ref _reportsMutationVersion);
            var previous = _reportsCache!;
            var needsFullSnapshot = previous.CursorUtcTicks <= 0 ||
                previous.LastFullRefreshUtcTicks <= 0 ||
                DateTime.UtcNow.Ticks - previous.LastFullRefreshUtcTicks >= TimeSpan.FromDays(1).Ticks;

            ReportsCacheDocument updated;
            bool reportsChanged;
            using (var response = await _httpClient.GetAsync(needsFullSnapshot
                ? "api/Reports/sync"
                : $"api/Reports/sync?since={previous.CursorUtcTicks.ToString(CultureInfo.InvariantCulture)}",
                cancellationToken))
            {
                if (await IsLegacyReportsSyncRouteAsync(response, cancellationToken))
                {
                    var reports = await _httpClient.GetFromJsonAsync<List<Report>>(
                        "api/Reports", _jsonOptions, cancellationToken) ?? new();
                    updated = new ReportsCacheDocument { Reports = reports };
                    reportsChanged = true;
                }
                else
                {
                    response.EnsureSuccessStatusCode();
                    var sync = await response.Content.ReadFromJsonAsync<ReportSyncResponse>(
                        _jsonOptions, cancellationToken)
                        ?? throw new InvalidDataException("The reports sync response was empty.");
                    if (sync.CursorUtcTicks <= 0 || sync.Reports is null)
                        throw new InvalidDataException("The reports sync response was invalid.");

                    var reports = sync.IsFullSnapshot
                        ? sync.Reports
                        : MergeReports(previous.Reports, sync.Reports, sync.DeletedReportIds);
                    updated = new ReportsCacheDocument
                    {
                        Reports = reports,
                        CursorUtcTicks = sync.CursorUtcTicks,
                        LastFullRefreshUtcTicks = sync.IsFullSnapshot
                            ? sync.CursorUtcTicks : previous.LastFullRefreshUtcTicks
                    };
                    reportsChanged = sync.IsFullSnapshot || sync.Reports.Count > 0 || sync.DeletedReportIds.Count > 0;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            _reportsCache = updated;
            _reportsLoadedFromServerThisSession = true;
            if (reportsChanged)
                Interlocked.Increment(ref _reportsVersion);
            _reportsLastChecked = DateTimeOffset.UtcNow;
            _reportsLastAttemptFinishedAt = _reportsLastChecked;
            if (mutationVersion != Volatile.Read(ref _reportsMutationVersion))
                _reportsLastChecked = DateTimeOffset.MinValue;
            ReportsRefreshFailed = false;
            await SaveReportsCacheAsync(updated);
            return updated.Reports.ToList();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Reports sync error]: {ex.Message}");
            ReportsRefreshFailed = true;
            _reportsLastAttemptFinishedAt = DateTimeOffset.UtcNow;
            _reportsLastChecked = DateTimeOffset.UtcNow - ListCacheDuration + TimeSpan.FromSeconds(30);
            if (!requireServerData && _reportsCache!.Reports.Count > 0)
                return _reportsCache.Reports.ToList();
            throw;
        }
        finally
        {
            _reportsSyncGate.Release();
        }
    }

    private static List<Report> MergeReports(List<Report> current, List<Report> changed, List<int> deletedIds)
    {
        var byId = new Dictionary<int, Report>();
        foreach (var report in current)
            byId[report.Id] = report;
        foreach (var report in changed)
            byId[report.Id] = report;
        foreach (var id in deletedIds)
            byId.Remove(id);
        return byId.Values.ToList();
    }

    private static async Task<bool> IsLegacyReportsSyncRouteAsync(HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
            return true;
        if (response.StatusCode != HttpStatusCode.BadRequest)
            return false;

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        return body.Contains("\"id\"", StringComparison.OrdinalIgnoreCase) &&
            body.Contains("'sync'", StringComparison.OrdinalIgnoreCase);
    }

    private async Task EnsureReportsCacheLoadedAsync()
    {
        if (_reportsCache is not null) return;
        await _reportsLoadGate.WaitAsync();
        try
        {
            _reportsCache ??= await LoadReportsCacheAsync();
        }
        finally
        {
            _reportsLoadGate.Release();
        }
    }

    public Task<Report?> GetReportAsync(int id) =>
        _httpClient.GetFromJsonAsync<Report>($"api/Reports/{id}", _jsonOptions);

    public async Task DeleteReportAsync(int id)
    {
        using var response = await _httpClient.DeleteAsync($"api/Reports/{id}");
        response.EnsureSuccessStatusCode();
        ClearListCache();
        Interlocked.Increment(ref _reportsMutationVersion);
        await _reportsSyncGate.WaitAsync();
        try
        {
            _reportsCache = new ReportsCacheDocument();
            _reportsLastChecked = DateTimeOffset.MinValue;
            DeleteReportsCacheFile();
        }
        finally
        {
            _reportsSyncGate.Release();
        }
    }

    public async Task<byte[]?> GetReportImageAsync(int id)
    {
        if (id <= 0) return null;
        try
        {
            using var response = await _httpClient.GetAsync($"api/Reports/{id}/image");
            if (!response.IsSuccessStatusCode ||
                response.Content.Headers.ContentType?.MediaType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) != true ||
                response.Content.Headers.ContentLength is > 12_000_000)
                return null;
            var bytes = await response.Content.ReadAsByteArrayAsync();
            return bytes.Length is > 0 and <= 12_000_000 ? bytes : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"[Report image] {ex}");
            return null;
        }
    }

    public async Task<int> SaveReportAsync(Report report)
    {
        if (report.UserId <= 0 && UserSession.CurrentUser is not null)
            report.UserId = UserSession.CurrentUser.Id;

        using var response = await _httpClient.PostAsJsonAsync("api/Reports", report);
        response.EnsureSuccessStatusCode();
        ClearListCache();

        Report saved = report;
        try
        {
            saved = await response.Content.ReadFromJsonAsync<Report>(_jsonOptions) ?? report;
        }
        catch { /* Keep submitted report object if response body is empty */ }

        await EnsureReportsCacheLoadedAsync();
        await _reportsSyncGate.WaitAsync();
        try
        {
            var previous = _reportsCache!;
            var reports = previous.Reports.Where(existing => existing.Id != saved.Id).ToList();
            reports.Insert(0, saved);
            var updated = new ReportsCacheDocument
            {
                Reports = reports,
                CursorUtcTicks = previous.CursorUtcTicks,
                LastFullRefreshUtcTicks = previous.LastFullRefreshUtcTicks
            };
            _reportsCache = updated;
            _reportsLastChecked = DateTimeOffset.MinValue;
            await SaveReportsCacheAsync(updated);
        }
        finally
        {
            _reportsSyncGate.Release();
        }

        return saved.Id > 0 ? saved.Id : 1;
    }

    private async Task<int?> SaveReportsCacheAsync(ReportsCacheDocument cache)
    {
        var location = await _locationService.GetRecentLocationForCacheAsync();
        if (location is null)
        {
            DeleteReportsCacheFile();
            return null;
        }

        var nearby = BuildNearbyCacheDocument(cache, location);
        return await WriteReportsCacheAsync(nearby) ? nearby.Reports.Count : null;
    }

    private async Task<ReportsCacheDocument> LoadReportsCacheAsync()
    {
        try
        {
            if (!File.Exists(ReportsCachePath))
                return new ReportsCacheDocument();

            var location = await _locationService.GetRecentLocationForCacheAsync();
            if (location is null || new FileInfo(ReportsCachePath).Length > MaxReportsCacheReadBytes)
            {
                DeleteReportsCacheFile();
                return new ReportsCacheDocument();
            }

            var json = await File.ReadAllTextAsync(ReportsCachePath);
            ReportsCacheDocument loaded;
            if (json.AsSpan().TrimStart().StartsWith("["))
                loaded = new ReportsCacheDocument
                {
                    Reports = JsonSerializer.Deserialize<List<Report>>(json, _jsonOptions) ?? new()
                };
            else
                loaded = JsonSerializer.Deserialize<ReportsCacheDocument>(json, _jsonOptions)
                    ?? new ReportsCacheDocument();

            // Old snapshots can still show pins offline. Request a full sync to fill in author names.
            if (loaded.Version != ReportsCacheVersion)
            {
                loaded.CursorUtcTicks = 0;
                loaded.LastFullRefreshUtcTicks = 0;
            }

            var nearby = BuildNearbyCacheDocument(loaded, location);
            if (new FileInfo(ReportsCachePath).Length > MaxReportsCacheBytes ||
                nearby.Version != loaded.Version ||
                nearby.Reports.Count != loaded.Reports.Count ||
                nearby.CursorUtcTicks != loaded.CursorUtcTicks ||
                loaded.Reports.Any(report =>
                    report.ImageUrl is not null && !IsHttpImageUrl(report.ImageUrl)))
                await WriteReportsCacheAsync(nearby);
            return nearby;
        }
        catch
        {
            DeleteReportsCacheFile();
            return new ReportsCacheDocument();
        }
    }

    private static ReportsCacheDocument BuildNearbyCacheDocument(ReportsCacheDocument source, Location location)
    {
        var reports = new List<Report>();
        var estimatedBytes = 256;
        foreach (var report in source.Reports
            .Where(report => report.Latitude.HasValue && report.Longitude.HasValue &&
                GeoCoordinateHelper.IsWithinKilometers(report.Latitude.Value, report.Longitude.Value,
                    location.Latitude, location.Longitude, ReportsCacheRadiusKilometers))
            .OrderByDescending(report => report.DateSubmitted)
            .ThenByDescending(report => report.Id))
        {
            if (reports.Count >= MaxCachedReports)
                break;
            var cachedReport = ForDiskCache(report);
            var reportBytes = JsonSerializer.SerializeToUtf8Bytes(cachedReport, _jsonOptions).Length + 1;
            if (estimatedBytes + reportBytes > MaxReportsCacheBytes)
                continue;
            reports.Add(cachedReport);
            estimatedBytes += reportBytes;
        }

        var isPartial = reports.Count != source.Reports.Count;
        var nearby = new ReportsCacheDocument
        {
            Version = ReportsCacheVersion,
            Reports = reports,
            CursorUtcTicks = isPartial ? 0 : source.CursorUtcTicks,
            LastFullRefreshUtcTicks = isPartial ? 0 : source.LastFullRefreshUtcTicks
        };
        while (reports.Count > 0 &&
               JsonSerializer.SerializeToUtf8Bytes(nearby, _jsonOptions).Length > MaxReportsCacheBytes)
        {
            reports.RemoveAt(reports.Count - 1);
            nearby.CursorUtcTicks = 0;
            nearby.LastFullRefreshUtcTicks = 0;
        }
        return nearby;
    }

    private static Report ForDiskCache(Report report) => new()
    {
        Id = report.Id,
        Title = report.Title,
        Description = report.Description,
        Category = report.Category,
        Location = report.Location,
        ImageUrl = IsHttpImageUrl(report.ImageUrl) ? report.ImageUrl : null,
        Status = report.Status,
        UserId = report.UserId,
        AuthorDisplayName = report.AuthorDisplayName,
        Latitude = report.Latitude,
        Longitude = report.Longitude,
        DateSubmitted = report.DateSubmitted,
        DateCreated = report.DateCreated,
        Votes = report.Votes,
        LastChangedUtcTicks = report.LastChangedUtcTicks
    };

    private static bool IsHttpImageUrl(string? imageUrl) =>
        Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https";

    private static async Task<bool> WriteReportsCacheAsync(ReportsCacheDocument cache)
    {
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(cache, _jsonOptions);
            var temporaryPath = ReportsCachePath + ".tmp";
            await File.WriteAllBytesAsync(temporaryPath, bytes);
            File.Move(temporaryPath, ReportsCachePath, overwrite: true);
            return true;
        }
        catch
        {
            DeleteReportsCacheFile();
            return false;
        }
    }

    private static void DeleteReportsCacheFile()
    {
        try { File.Delete(ReportsCachePath); } catch { /* No usable disk cache */ }
        try { File.Delete(ReportsCachePath + ".tmp"); } catch { /* No usable disk cache */ }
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
        Interlocked.Increment(ref _reportsMutationVersion);
        _reportsLastChecked = DateTimeOffset.MinValue;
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
        Interlocked.Increment(ref _reportsMutationVersion);
        _reportsLastChecked = DateTimeOffset.MinValue;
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

    public sealed record ChatContact(int Id, string Username, string Email, string Role);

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

    public async Task<bool> MarkThreadReadAsync(string senderEmail)
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null || string.IsNullOrWhiteSpace(senderEmail))
            return false;
        try
        {
            var encoded = Uri.EscapeDataString(senderEmail.Trim());
            using var response = await _httpClient.PutAsync($"api/Messages/read/{encoded}", null);
            if (response.IsSuccessStatusCode)
            {
                ClearListCache();
                return true;
            }
        }
        catch { /* Gracefully ignore if older server does not expose read endpoint yet */ }
        return false;
    }

    public async Task<bool> DeleteMessageAsync(int messageId)
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null || messageId <= 0)
            return false;
        using var response = await _httpClient.DeleteAsync($"api/Messages/{messageId}");
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
            return false;
        response.EnsureSuccessStatusCode();
        ClearListCache();
        return true;
    }

    public async Task<List<ChatContact>> GetChatContactsAsync(bool forceRefresh = false)
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null)
            return new List<ChatContact>();

        return await GetCachedListAsync<ChatContact>(
            "api/Messages/contacts", forceRefresh, TimeSpan.FromMinutes(2));
    }

    public async Task<string?> GetUserEmailByIdAsync(int userId)
    {
        if (userId <= 0 || _httpClient.DefaultRequestHeaders.Authorization is null)
            return null;
        try
        {
            var contacts = await GetChatContactsAsync(false);
            return contacts.FirstOrDefault(c => c.Id == userId)?.Email;
        }
        catch { return null; }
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

    // =========================================================================
    // NOTIFICATIONS API METHODS
    // =========================================================================

    public sealed record NotificationPreferencesDto(
        bool MessagesPushEnabled,
        bool MessagesEmailEnabled,
        bool CareRequestsPushEnabled,
        bool CareRequestsEmailEnabled,
        bool VolunteerTasksPushEnabled,
        bool VolunteerTasksEmailEnabled,
        bool ReportsPushEnabled,
        bool ReportsEmailEnabled);

    public async Task<NotificationPreferencesDto?> GetNotificationPreferencesAsync()
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null)
            return null;

        try
        {
            return await _httpClient.GetFromJsonAsync<NotificationPreferencesDto>("api/Users/me/notifications", _jsonOptions);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error loading notification preferences: {ex.Message}");
            return null;
        }
    }

    public async Task<NotificationPreferencesDto?> UpdateNotificationPreferencesAsync(NotificationPreferencesDto preferences)
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null)
            return null;

        try
        {
            using var response = await _httpClient.PutAsJsonAsync("api/Users/me/notifications", preferences, _jsonOptions);
            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content.ReadFromJsonAsync<NotificationPreferencesDto>(_jsonOptions);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error updating notification preferences: {ex.Message}");
            return null;
        }
    }

    public async Task<List<AppNotification>> GetNotificationsAsync(bool forceRefresh = false)
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null)
        {
            System.Diagnostics.Debug.WriteLine("[GetNotificationsAsync] No auth token set.");
            return new List<AppNotification>();
        }

        try
        {
            var items = await GetCachedListAsync<AppNotification>("api/Notifications", forceRefresh, TimeSpan.FromMinutes(2));
            System.Diagnostics.Debug.WriteLine($"[GetNotificationsAsync] Loaded {items.Count} notifications from server.");
            return items;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[GetNotificationsAsync ERROR]: {ex}");
            return new List<AppNotification>();
        }
    }

    public async Task<bool> MarkNotificationReadAsync(int notificationId)
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null || notificationId <= 0)
            return false;
        try
        {
            using var response = await _httpClient.PutAsync($"api/Notifications/{notificationId}/read", null);
            if (response.IsSuccessStatusCode)
            {
                ClearListCache();
                return true;
            }
        }
        catch { /* Gracefully handle if endpoint is pending backend deployment */ }
        return false;
    }

    public async Task<bool> MarkAllNotificationsReadAsync()
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null)
            return false;
        try
        {
            using var response = await _httpClient.PutAsync("api/Notifications/read-all", null);
            if (response.IsSuccessStatusCode)
            {
                ClearListCache();
                return true;
            }
        }
        catch { /* Gracefully handle if endpoint is pending backend deployment */ }
        return false;
    }

    public async Task<HttpStatusCode?> SendTestEmailNotificationAsync()
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null)
            return HttpStatusCode.Unauthorized;

        try
        {
            using var response = await _httpClient.PostAsync("api/Notifications/send-email", null);
            if (response.IsSuccessStatusCode)
                ClearListCache();
            return response.StatusCode;
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> UpdateEmailPreferencesAsync(string userEmail, bool receiveEmails)
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null)
            return false;

        try
        {
            var preferencePayload = new { Email = userEmail, ReceiveEmailAlerts = receiveEmails };
            var response = await _httpClient.PostAsJsonAsync("api/Notifications/preferences", preferencePayload);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error updating email preferences: {ex.Message}");
            return false;
        }
    }
}