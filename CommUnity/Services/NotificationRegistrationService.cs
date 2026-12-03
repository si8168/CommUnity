using System.Net.Http.Headers;
using System.Net.Http.Json;
using CommUnity.Shared.Models;
#if ANDROID
using Plugin.Firebase.CloudMessaging;
#endif

namespace CommUnity.Services
{
    public class NotificationRegistrationService
    {
        private readonly HttpClient _httpClient;
        private readonly SessionService _sessionService;

        public NotificationRegistrationService(HttpClient httpClient, SessionService sessionService)
        {
            _httpClient = httpClient;
            _sessionService = sessionService;
            if (_httpClient.BaseAddress is null && Uri.TryCreate(ApiConfiguration.BaseUrl, UriKind.Absolute, out var baseUri))
            {
                _httpClient.BaseAddress = baseUri;
            }
        }

        private async Task<bool> AttachAuthHeaderAsync()
        {
            string? token = null;

            if (_sessionService is not null)
            {
                var type = _sessionService.GetType();
                foreach (var propName in new[] { "Token", "AuthToken", "SessionToken", "AccessToken", "JwtToken" })
                {
                    var prop = type.GetProperty(propName);
                    if (prop?.GetValue(_sessionService) is string val && !string.IsNullOrWhiteSpace(val))
                    {
                        token = val;
                        break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                foreach (var key in new[] { "session_token", "auth_token", "access_token", "jwt_token" })
                {
                    try
                    {
                        var stored = await SecureStorage.Default.GetAsync(key);
                        if (!string.IsNullOrWhiteSpace(stored))
                        {
                            token = stored;
                            break;
                        }
                    }
                    catch
                    {
                        // Ignore SecureStorage read errors
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(token))
            {
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);
                return true;
            }

            return _httpClient.DefaultRequestHeaders.Authorization is not null;
        }

        public async Task RegisterDeviceTokenAsync(int userId = 0, string? explicitToken = null)
        {
            int effectiveUserId = userId > 0 ? userId : (UserSession.CurrentUser?.Id ?? 0);
            if (effectiveUserId <= 0)
                return;

            var hasAuth = await AttachAuthHeaderAsync();
            if (!hasAuth)
            {
                System.Diagnostics.Debug.WriteLine($"[FCM] Deferring register for User {effectiveUserId}: not authenticated yet.");
                return;
            }

            bool pushEnabled = Preferences.Default.Get("PushNotificationsEnabled", true);
            if (!pushEnabled)
            {
                await UnregisterDeviceTokenAsync(effectiveUserId);
                return;
            }

#if ANDROID
            try
            {
                string? token = explicitToken;
                if (string.IsNullOrWhiteSpace(token))
                {
                    await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
                    token = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();
                }

                if (!string.IsNullOrWhiteSpace(token))
                {
                    Preferences.Default.Set("CurrentFcmToken", token);

                    var payload = new
                    {
                        UserId = effectiveUserId,
                        FcmToken = token,
                        Platform = "Android"
                    };

                    using var response = await _httpClient.PostAsJsonAsync("api/notifications/register-token", payload);
                    System.Diagnostics.Debug.WriteLine($"[FCM] Token registered for User {effectiveUserId}: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FCM] Token registration failed for User {effectiveUserId}: {ex.Message}");
            }
#endif
        }

        public async Task UnregisterDeviceTokenAsync(int userId = 0)
        {
            int effectiveUserId = userId > 0 ? userId : (UserSession.CurrentUser?.Id ?? 0);
            if (effectiveUserId <= 0)
                return;

            var token = Preferences.Default.Get("CurrentFcmToken", string.Empty);

            try
            {
                var hasAuth = await AttachAuthHeaderAsync();
                if (!hasAuth)
                {
                    System.Diagnostics.Debug.WriteLine($"[FCM] Skipping unregister for User {effectiveUserId}: no auth token found.");
                    Preferences.Default.Remove("CurrentFcmToken");
                    return;
                }

                var payload = new { UserId = effectiveUserId, FcmToken = token };
                using var response = await _httpClient.PostAsJsonAsync("api/notifications/unregister-token", payload);
                System.Diagnostics.Debug.WriteLine($"[FCM] Token unregistered for User {effectiveUserId}: {response.StatusCode}");
                Preferences.Default.Remove("CurrentFcmToken");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FCM] Token unregister failed for User {effectiveUserId}: {ex.Message}");
            }
        }
    }
}