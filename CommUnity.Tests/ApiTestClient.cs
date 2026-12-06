using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit.Sdk;

namespace CommUnity.Tests;

internal sealed record ApiResponse(HttpStatusCode Status, byte[] Bytes, JsonNode? Json)
{
    public string Text => Encoding.UTF8.GetString(Bytes);
}

internal sealed class ApiTestClient : IDisposable
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
    private readonly string _baseUrl;

    private ApiTestClient(string baseUrl) => _baseUrl = baseUrl.TrimEnd('/');

    public static ApiTestClient Create()
    {
        var overrideUrl = Environment.GetEnvironmentVariable("COMMUNITY_TEST_API_URL");
        var baseUrl = string.IsNullOrWhiteSpace(overrideUrl)
            ? CommUnity.Services.ApiConfiguration.BaseUrl
            : overrideUrl;
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
            throw new ArgumentException("COMMUNITY_TEST_API_URL must be an HTTP(S) API base URL without credentials, query, or fragment");
        if (uri.Scheme != "https" && uri.Host is not ("localhost" or "127.0.0.1" or "::1" or "[::1]"))
            throw new ArgumentException("Remote API tests require HTTPS");
        return new ApiTestClient(baseUrl);
    }

    public async Task<ApiResponse> SendAsync(HttpMethod method, string path, object? payload = null, string? token = null)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            using var request = new HttpRequestMessage(method, _baseUrl + path);
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.Accept.ParseAdd("application/json");
            if (payload is not null)
                request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var response = await _http.SendAsync(request);
            var bytes = await response.Content.ReadAsByteArrayAsync();
            if (response.StatusCode == HttpStatusCode.TooManyRequests && path.StartsWith("/api/auth/", StringComparison.Ordinal)
                && attempt < 7)
            {
                var ceiling = Math.Min(60, 1 << attempt);
                await Task.Delay(TimeSpan.FromSeconds(Random.Shared.NextDouble() * ceiling));
                continue;
            }
            var json = response.Content.Headers.ContentType?.MediaType == "application/json" && bytes.Length > 0
                ? JsonNode.Parse(bytes) : null;
            return new ApiResponse(response.StatusCode, bytes, json);
        }
        throw new InvalidOperationException("The HTTP retry limit was exceeded");
    }

    public void Dispose() => _http.Dispose();
}
