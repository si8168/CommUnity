namespace CommUnity
{
    public partial class App : Application
    {
        private readonly DatabaseService _databaseService;

        public App(DatabaseService databaseService)
        {
            _databaseService = databaseService;
            InitializeComponent();
            Helpers.ThemePreviewHelper.InitializeMode();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell(_databaseService));
        }
    }
}
