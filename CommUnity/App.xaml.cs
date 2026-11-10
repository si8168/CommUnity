namespace CommUnity
{
    public partial class App : Application
    {
        private readonly DatabaseService _databaseService;
        private readonly IServiceProvider _services;

        public App(DatabaseService databaseService, IServiceProvider services)
        {
            _databaseService = databaseService;
            _services = services;
            InitializeComponent();
            Helpers.ThemePreviewHelper.InitializeMode();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell(_databaseService, _services));
        }
    }
}
