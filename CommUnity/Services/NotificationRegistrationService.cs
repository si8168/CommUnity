using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using CommUnity.Shared.Models;
#if ANDROID
using Android;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Plugin.Firebase.CloudMessaging;
#endif

namespace CommUnity.Services
{
    public class NotificationRegistrationService
    {
        private static readonly SemaphoreSlim LogLock = new(1, 1);
        private static string LogFilePath =>
            Path.Combine(FileSystem.AppDataDirectory, "push-debug.log");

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

        public static async Task AppendDiagnosticLogAsync(string message)
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}";
            System.Diagnostics.Debug.WriteLine(line);

            await LogLock.WaitAsync();
            try
            {
                await File.AppendAllTextAsync(LogFilePath, line + System.Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // Ignore file write errors
            }
            finally
            {
                LogLock.Release();
            }
        }

        public static async Task<string> ReadDiagnosticLogsAsync(int maxLines = 40)
        {
            await LogLock.WaitAsync();
            try
            {
                if (!File.Exists(LogFilePath))
                    return "No push diagnostic logs recorded yet.";

                var lines = await File.ReadAllLinesAsync(LogFilePath, Encoding.UTF8);
                if (lines.Length == 0)
                    return "Push diagnostic log is empty.";

                var recent = lines.Skip(Math.Max(0, lines.Length - maxLines));
                return string.Join(System.Environment.NewLine, recent);
            }
            catch (Exception ex)
            {
                return $"Could not read push log: {ex.Message}";
            }
            finally
            {
                LogLock.Release();
            }
        }

        public static async Task ClearDiagnosticLogsAsync()
        {
            await LogLock.WaitAsync();
            try
            {
                if (File.Exists(LogFilePath))
                    File.Delete(LogFilePath);
            }
            catch
            {
                // Ignore file delete errors
            }
            finally
            {
                LogLock.Release();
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

        public static void EnsurePostNotificationsPermission()
        {
#if ANDROID
            if (Build.VERSION.SdkInt < BuildVersionCodes.Tiramisu)
            {
                _ = AppendDiagnosticLogAsync("[FCM] Android API < 33; POST_NOTIFICATIONS runtime check not needed.");
                return;
            }

            var activity = Platform.CurrentActivity;
            if (activity is null)
            {
                _ = AppendDiagnosticLogAsync("[FCM] POST_NOTIFICATIONS skipped: CurrentActivity is null.");
                return;
            }

            var granted = ContextCompat.CheckSelfPermission(activity, Manifest.Permission.PostNotifications) == Permission.Granted;
            _ = AppendDiagnosticLogAsync($"[FCM] POST_NOTIFICATIONS granted={granted}");
            if (!granted)
            {
                ActivityCompat.RequestPermissions(
                    activity,
                    [Manifest.Permission.PostNotifications],
                    1091);
            }
#endif
        }

        public async Task RegisterDeviceTokenAsync(int userId = 0, string? explicitToken = null)
        {
            int effectiveUserId = userId > 0 ? userId : (UserSession.CurrentUser?.Id ?? 0);
            if (effectiveUserId <= 0)
            {
                await AppendDiagnosticLogAsync("[FCM] Skipping register: no signed-in user ID.");
                return;
            }

            var hasAuth = await AttachAuthHeaderAsync();
            if (!hasAuth)
            {
                await AppendDiagnosticLogAsync($"[FCM] Deferring register for User {effectiveUserId}: not authenticated yet.");
                return;
            }

            bool pushEnabled = Preferences.Default.Get("PushNotificationsEnabled", true);
            if (!pushEnabled)
            {
                await AppendDiagnosticLogAsync($"[FCM] PushNotificationsEnabled is false for User {effectiveUserId}; unregistering.");
                await UnregisterDeviceTokenAsync(effectiveUserId);
                return;
            }

#if ANDROID
            try
            {
                EnsurePostNotificationsPermission();

                string? token = explicitToken;
                if (string.IsNullOrWhiteSpace(token))
                {
                    await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
                    token = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();
                }

                if (string.IsNullOrWhiteSpace(token))
                {
                    await AppendDiagnosticLogAsync($"[FCM] GetTokenAsync returned empty token for User {effectiveUserId}.");
                    return;
                }

                Preferences.Default.Set("CurrentFcmToken", token);

                var payload = new
                {
                    UserId = effectiveUserId,
                    FcmToken = token,
                    Platform = "Android"
                };

                using var response = await _httpClient.PostAsJsonAsync("api/notifications/register-token", payload);
                var body = string.Empty;
                try { body = await response.Content.ReadAsStringAsync(); } catch { }
                await AppendDiagnosticLogAsync(
                    $"[FCM] Token register for User {effectiveUserId}: {(int)response.StatusCode} ({response.ReasonPhrase}) | Body={body}");
            }
            catch (Exception ex)
            {
                await AppendDiagnosticLogAsync($"[FCM] Token registration failed for User {effectiveUserId}: {ex.Message}");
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
                    await AppendDiagnosticLogAsync($"[FCM] Skipping unregister for User {effectiveUserId}: no auth token found.");
                    Preferences.Default.Remove("CurrentFcmToken");
                    return;
                }

                var payload = new { UserId = effectiveUserId, FcmToken = token };
                using var response = await _httpClient.PostAsJsonAsync("api/notifications/unregister-token", payload);
                await AppendDiagnosticLogAsync($"[FCM] Token unregistered for User {effectiveUserId}: {response.StatusCode}");
                Preferences.Default.Remove("CurrentFcmToken");
            }
            catch (Exception ex)
            {
                await AppendDiagnosticLogAsync($"[FCM] Token unregister failed for User {effectiveUserId}: {ex.Message}");
            }
        }
    }
}