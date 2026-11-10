using System.Net.Http.Headers;
using System.Net.Http.Json;
using CommUnity.Shared.Models;

namespace CommUnity.Services;

public class ReportService
{
    private readonly HttpClient _httpClient;
    private const string ApiEndpoint = "https://community-app-f2ftfbczf2hba2ae.newzealandnorth-01.azurewebsites.net/api/reports";

    public ReportService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    private async Task AttachAuthHeaderAsync()
    {
        try
        {
            var token = await SecureStorage.Default.GetAsync("auth_token");
            if (!string.IsNullOrEmpty(token))
            {
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[SecureStorage Error]: {ex.Message}");
        }
    }

    public async Task<List<Report>> GetReportsAsync()
    {
        try
        {
            await AttachAuthHeaderAsync();
            var response = await _httpClient.GetAsync(ApiEndpoint);

            if (response.IsSuccessStatusCode)
            {
                return await response.Content.ReadFromJsonAsync<List<Report>>() ?? new List<Report>();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[GetReportsAsync Error]: {ex.Message}");
        }

        return new List<Report>();
    }

    public async Task<(bool Success, string ErrorDetails)> CreateReportAsync(Report newReport)
    {
        try
        {
            await AttachAuthHeaderAsync();
            var response = await _httpClient.PostAsJsonAsync(ApiEndpoint, newReport);

            if (response.IsSuccessStatusCode)
            {
                return (true, string.Empty);
            }

            string serverResponseBody = await response.Content.ReadAsStringAsync();
            string errorInfo = $"{(int)response.StatusCode} {response.ReasonPhrase} - {serverResponseBody}";
            return (false, errorInfo);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }
}