using CommUnity.Services;
using CommUnity.ViewModels;
using CommUnity.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Hosting;

namespace CommUnity
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
#if !WINDOWS
                .UseMauiMaps() // Native map handler enabled for Android / iOS / MacCatalyst
#endif
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            // 1. Register Core Services & HttpClient
            builder.Services.AddHttpClient();
            builder.Services.AddSingleton<DatabaseService>();
            builder.Services.AddSingleton<LocationService>();
            builder.Services.AddSingleton<BackgroundDataSyncService>();
            builder.Services.AddSingleton<SessionService>();
            builder.Services.AddSingleton<ReportService>();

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
