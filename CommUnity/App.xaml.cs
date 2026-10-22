namespace CommUnity
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            SettingsColorService.ApplySavedColors();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell());
        }
    }
}
