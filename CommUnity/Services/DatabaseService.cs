using System.Net.Http.Json;
using CommUnity.Shared.Models;

namespace CommUnity;

public class DatabaseService
{
    private readonly HttpClient _httpClient;

    // Dynamically swap localhost for the Android emulator IP
    private readonly string _baseUrl = DeviceInfo.Platform == DevicePlatform.Android
        ? "http://10.0.2.2:5121"
        : "http://localhost:5121";

    public DatabaseService()
    {
        _httpClient = new HttpClient();
    }

    // --- Users ---
    public async Task<List<User>> GetUsersAsync()
    {
        return await _httpClient.GetFromJsonAsync<List<User>>($"{_baseUrl}/api/Users") ?? new List<User>();
    }

    public async Task<User> GetUserByEmailAsync(string email)
    {
        // Fetches all users and filters locally since we don't have a specific email endpoint yet
        var users = await GetUsersAsync();
        return users.FirstOrDefault(u => u.Email == email);
    }

    public async Task<int> SaveUserAsync(User user)
    {
        var response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/Users", user);
        response.EnsureSuccessStatusCode();
        return 1; // Returns 1 to satisfy your existing method signatures without breaking the UI
    }

    // --- Care Requests ---
    public async Task<List<CareRequest>> GetCareRequestsAsync()
    {
        return await _httpClient.GetFromJsonAsync<List<CareRequest>>($"{_baseUrl}/api/CareRequests") ?? new List<CareRequest>();
    }

    public async Task<int> SaveCareRequestAsync(CareRequest careRequest)
    {
        var response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/CareRequests", careRequest);
        response.EnsureSuccessStatusCode();
        return 1;
    }

    // --- Volunteer Tasks ---
    public async Task<List<VolunteerTask>> GetVolunteerTasksAsync()
    {
        return await _httpClient.GetFromJsonAsync<List<VolunteerTask>>($"{_baseUrl}/api/VolunteerTasks") ?? new List<VolunteerTask>();
    }

    public async Task<int> SaveVolunteerTaskAsync(VolunteerTask task)
    {
        var response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/VolunteerTasks", task);
        response.EnsureSuccessStatusCode();
        return 1;
    }

    // --- Reports ---
    public async Task<List<Report>> GetReportsAsync()
    {
        return await _httpClient.GetFromJsonAsync<List<Report>>($"{_baseUrl}/api/Reports") ?? new List<Report>();
    }

    public async Task<int> SaveReportAsync(Report report)
    {
        var response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/Reports", report);
        response.EnsureSuccessStatusCode();
        return 1;
    }

    // --- Messages ---
    public async Task<List<Message>> GetMessagesAsync()
    {
        return await _httpClient.GetFromJsonAsync<List<Message>>($"{_baseUrl}/api/Messages") ?? new List<Message>();
    }

    public async Task<int> SaveMessageAsync(Message message)
    {
        var response = await _httpClient.PostAsJsonAsync($"{_baseUrl}/api/Messages", message);
        response.EnsureSuccessStatusCode();
        return 1;
    }
}