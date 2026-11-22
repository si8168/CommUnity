using System.Net.Http.Headers;
using System.Net.Http.Json;
#if ANDROID
using Plugin.Firebase.CloudMessaging;
#endif

namespace CommUnity.Services
{
    public class NotificationRegistrationService
    {
        private readonly HttpClient _httpClient;
        private readonly SessionService _sessionService;

        private const string ApiBaseUrl = "https://community-app-f2ftfbczf2hba2ae.newzealandnorth-01.azurewebsites.net";

        public NotificationRegistrationService(HttpClient httpClient, SessionService sessionService)
        {
            _httpClient = httpClient;
            _sessionService = sessionService;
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
                foreach (var key in new[] { "auth_token", "session_token", "access_token", "jwt_token" })
                {
                    try
                    {
                        var stored = await SecureStorage.GetAsync(key);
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

        public async Task RegisterDeviceTokenAsync(int userId)
        {
            int effectiveUserId = userId > 0 ? userId : (UserSession.CurrentUser?.Id ?? 0);
            if (effectiveUserId <= 0)
                return;

            bool pushEnabled = Preferences.Get("PushNotificationsEnabled", true);
            if (!pushEnabled)
            {
                await UnregisterDeviceTokenAsync(effectiveUserId);
                return;
            }

#if ANDROID
            try
            {
                var hasAuth = await AttachAuthHeaderAsync();
                if (!hasAuth)
                {
                    System.Diagnostics.Debug.WriteLine($"[FCM] Skipping register for User {effectiveUserId}: no auth token found.");
                }

                await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
                var token = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();

                if (!string.IsNullOrWhiteSpace(token))
                {
                    Preferences.Set("CurrentFcmToken", token);

                    var payload = new
                    {
                        UserId = effectiveUserId,
                        FcmToken = token,
                        Platform = "Android"
                    };

                    var response = await _httpClient.PostAsJsonAsync($"{ApiBaseUrl}/api/notifications/register-token", payload);
                    System.Diagnostics.Debug.WriteLine($"[FCM] Token registered for User {effectiveUserId}: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FCM] Token registration failed for User {effectiveUserId}: {ex.Message}");
            }
#endif
        }

        public async Task UnregisterDeviceTokenAsync(int userId)
        {
            int effectiveUserId = userId > 0 ? userId : (UserSession.CurrentUser?.Id ?? 0);
            if (effectiveUserId <= 0)
                return;

            var token = Preferences.Get("CurrentFcmToken", string.Empty);

            try
            {
                var hasAuth = await AttachAuthHeaderAsync();
                if (!hasAuth)
                {
                    System.Diagnostics.Debug.WriteLine($"[FCM] WARNING: Unregister skipped/unauthenticated for User {effectiveUserId}; no auth token found.");
                }

                var payload = new { UserId = effectiveUserId, FcmToken = token };
                var response = await _httpClient.PostAsJsonAsync($"{ApiBaseUrl}/api/notifications/unregister-token", payload);
                System.Diagnostics.Debug.WriteLine($"[FCM] Token unregistered for User {effectiveUserId}: {response.StatusCode}");
                Preferences.Remove("CurrentFcmToken");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FCM] Token unregister failed for User {effectiveUserId}: {ex.Message}");
            }
        }
    }
}