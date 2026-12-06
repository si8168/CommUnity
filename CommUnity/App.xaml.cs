using CommUnity.Services;
using CommUnity.Shared.Models;

namespace CommUnity
{
    public partial class App : Application
    {
        private readonly DatabaseService _databaseService;
        private readonly Services.BackgroundDataSyncService _backgroundSync;
        private readonly IServiceProvider _services;

        public App(DatabaseService databaseService,
            Services.BackgroundDataSyncService backgroundSync, IServiceProvider services)
        {
            _databaseService = databaseService;
            _backgroundSync = backgroundSync;
            _services = services;
            InitializeComponent();
            Helpers.ThemePreviewHelper.InitializeMode();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            var window = new Window(new AppShell(_databaseService, _backgroundSync, _services));
            window.Activated += (_, _) => OnWindowActiveOrResumed();
            window.Resumed += (_, _) => OnWindowActiveOrResumed();
            window.Stopped += (_, _) => _backgroundSync.Stop();
            window.Destroying += (_, _) => _backgroundSync.Stop();
            return window;
        }

        private void OnWindowActiveOrResumed()
        {
            _backgroundSync.Start();

            if (UserSession.CurrentUser is { Id: > 0 } currentUser)
            {
                var regService = _services.GetService<NotificationRegistrationService>();
                if (regService is not null)
                {
                    _ = regService.RegisterDeviceTokenAsync(currentUser.Id);
                }
            }
        }
    }
}