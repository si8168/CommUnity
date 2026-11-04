using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CommUnity.Shared.Models;

namespace CommUnity;

public class DatabaseService
{
    private const string ApiBaseUrl = "https://chargedpi.tail0bd009.ts.net/";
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
        return login.User;
    }

    public async Task<bool> RegisterAsync(string username, string email, string password)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/auth/register", new { Username = username, Email = email, Password = password });
        if (response.StatusCode == HttpStatusCode.Conflict)
            return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    public void SignOut() => _httpClient.DefaultRequestHeaders.Authorization = null;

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

    public async Task<int> SaveReportAsync(Report report)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/Reports", report);
        response.EnsureSuccessStatusCode();
        return 1;
    }

    public async Task<List<Message>> GetMessagesAsync() =>
        _httpClient.DefaultRequestHeaders.Authorization is null
            ? new List<Message>()
            : await _httpClient.GetFromJsonAsync<List<Message>>("api/Messages") ?? new List<Message>();

    public async Task<int> SaveMessageAsync(Message message)
    {
        using var response = await _httpClient.PostAsJsonAsync("api/Messages", message);
        response.EnsureSuccessStatusCode();
        return 1;
    }
}
