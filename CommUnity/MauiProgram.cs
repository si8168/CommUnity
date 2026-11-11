using CommUnity.Services;
using CommUnity.ViewModels;
using CommUnity.Views;
using Microsoft.Extensions.DependencyInjection;
using CommUnity.Services;
using Microsoft.Extensions.Logging;

namespace CommUnity
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            // 1. Register Core Services & HttpClient
            builder.Services.AddHttpClient();
            builder.Services.AddSingleton<DatabaseService>();
            builder.Services.AddSingleton<LocationService>();
            builder.Services.AddSingleton<SessionService>();
            builder.Services.AddSingleton<ReportService>();

            // 2. Register ViewModels
            builder.Services.AddTransient<ReportIssueViewModel>();

            // 3. Register Views & Pages
            builder.Services.AddTransient<MainPage>();
            builder.Services.AddTransient<LoginPage>();
            builder.Services.AddTransient<Signup>();
            builder.Services.AddTransient<ProfilePage>();
            builder.Services.AddTransient<ReportIssuePage>();
            builder.Services.AddTransient<CareRequestsPage>();
            builder.Services.AddTransient<VolunteerTasksPage>();
            builder.Services.AddTransient<MapPage>();
            builder.Services.AddTransient<MessagesPage>();
            builder.Services.AddTransient<AdminPanel>();
            builder.Services.AddTransient<SettingsPage>();
            builder.Services.AddTransient<CreateCareRequestPage>();
            builder.Services.AddTransient<TaskDetailsPage>();
            builder.Services.AddTransient<ChatThreadPage>();
            builder.Services.AddTransient<ReportDetailsPage>();
            builder.Services.AddTransient<ReportsPage>();
            builder.Services.AddTransient<CreateVolunteerTaskPage>();
            builder.Services.AddTransient<NotificationsPage>();
            builder.Services.AddTransient<AboutPage>();
            builder.Services.AddSingleton<ReportService>();
            builder.Services.AddTransient<ReportIssueViewModel>();
            builder.Services.AddTransient<ReportIssuePage>();
            builder.Services.AddTransient<ReportsPage>();

#if DEBUG
            builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}
