using CommUnity.Views;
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

            // Register Local Database Service for Dependency Injection
            builder.Services.AddSingleton<DatabaseService>();

            // Register all Pages for DI
            builder.Services.AddTransient<LoginPage>();
            builder.Services.AddTransient<Signup>();
            builder.Services.AddTransient<ProfilePage>();
            builder.Services.AddTransient<ReportIssuePage>();
            builder.Services.AddTransient<CareRequestsPage>();
            builder.Services.AddTransient<VolunteerTasksPage>();
            builder.Services.AddTransient<MapPage>();
            builder.Services.AddTransient<MessagesPage>();
            builder.Services.AddTransient<AdminPanel>();

#if DEBUG
            builder.Logging.AddDebug();
#endif

            return builder.Build();
        }
    }
}