using CommUnity.Services;
using CommUnity.ViewModels;
using CommUnity.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Hosting;
using Microsoft.Maui.LifecycleEvents;

#if ANDROID
using Android;
using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Plugin.Firebase;
using Plugin.Firebase.Core.Platforms.Android;
using Plugin.Firebase.CloudMessaging;
#endif

namespace CommUnity
{
    public static class MauiProgram
    {
        private const int PostNotificationsRequestCode = 1091;

        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureLifecycleEvents(events =>
                {
#if ANDROID
                    events.AddAndroid(android => android.OnCreate(async (activity, bundle) =>
                    {
                        try
                        {
                            if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
                            {
                                var channelId = "community_default";
                                var channel = new NotificationChannel(
                                    channelId,
                                    "CommUnity Notifications",
                                    NotificationImportance.High);

                                var notificationManager = (NotificationManager?)activity.GetSystemService(Android.Content.Context.NotificationService);
                                notificationManager?.CreateNotificationChannel(channel);
                                FirebaseCloudMessagingImplementation.ChannelId = channelId;
                            }

                            if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu)
                            {
                                var granted = ContextCompat.CheckSelfPermission(activity, Manifest.Permission.PostNotifications) == Permission.Granted;
                                System.Diagnostics.Debug.WriteLine($"[Push] POST_NOTIFICATIONS granted={granted}");
                                if (!granted)
                                {
                                    ActivityCompat.RequestPermissions(
                                        activity,
                                        [Manifest.Permission.PostNotifications],
                                        PostNotificationsRequestCode);
                                }
                            }

                            CrossFirebase.Initialize(activity, () => Platform.CurrentActivity);
                            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();

                            // Listen for incoming notifications when app is running
                            CrossFirebaseCloudMessaging.Current.NotificationReceived += (sender, e) =>
                            {
                                System.Diagnostics.Debug.WriteLine(
                                    $"FCM Notification Received: {e.Notification?.Title} - {e.Notification?.Body}");

                                string? route = null;
                                if (e.Notification?.Data != null &&
                                    e.Notification.Data.TryGetValue("route", out var routeVal))
                                {
                                    route = routeVal;
                                }

                                NotificationsPage.RecordForegroundPush(
                                    e.Notification?.Title,
                                    e.Notification?.Body,
                                    route);
                            };

                            // Listen for token changes/refreshes and register with the API
                            CrossFirebaseCloudMessaging.Current.TokenChanged += async (sender, e) =>
                            {
                                System.Diagnostics.Debug.WriteLine($"FCM Token Refreshed: {e.Token}");
                                if (string.IsNullOrWhiteSpace(e.Token))
                                    return;

                                Preferences.Default.Set("CurrentFcmToken", e.Token);

                                var services = IPlatformApplication.Current?.Services;
                                var regService = services?.GetService<NotificationRegistrationService>();
                                if (regService is not null)
                                {
                                    await regService.RegisterDeviceTokenAsync(explicitToken: e.Token);
                                }
                            };
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Firebase initialization error: {ex}");
                        }
                    }));
#endif
                })
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            // 1. Register Core Services & HttpClient
            builder.Services.AddHttpClient();
            builder.Services.AddSingleton<HttpClient>();
            builder.Services.AddSingleton<ArticleImageService>();
            builder.Services.AddSingleton<LocationService>();
            builder.Services.AddSingleton<DatabaseService>();
            builder.Services.AddSingleton<BackgroundDataSyncService>();
            builder.Services.AddSingleton<SessionService>();
            builder.Services.AddSingleton<ReportService>();
            builder.Services.AddSingleton<NotificationRegistrationService>();

            // 2. Register ViewModels
            builder.Services.AddTransient<ReportIssueViewModel>();

            // 3. Register Views & Pages
            builder.Services.AddTransient<Home>();
            builder.Services.AddTransient<LoginPage>();
            builder.Services.AddTransient<Signup>();
            builder.Services.AddTransient<ProfilePage>();
            builder.Services.AddTransient<ReportsPage>();
            builder.Services.AddTransient<ReportIssuePage>();
            builder.Services.AddTransient<CareRequestsPage>();
            builder.Services.AddTransient<VolunteerTasksPage>();
            builder.Services.AddTransient<MapPage>();
            builder.Services.AddTransient<MessagesPage>();
            builder.Services.AddTransient<AdminPanel>();
            builder.Services.AddTransient<SettingsPage>();
            builder.Services.AddTransient<CreateCareRequestPage>();
            builder.Services.AddTransient<CareRequestDetailsPage>();
            builder.Services.AddTransient<TaskDetailsPage>();
            builder.Services.AddTransient<ChatThreadPage>();
            builder.Services.AddTransient<ReportDetailsPage>();
            builder.Services.AddTransient<CreateVolunteerTaskPage>();
            builder.Services.AddTransient<NotificationsPage>();
            builder.Services.AddTransient<AboutPage>();

#if DEBUG
            builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}