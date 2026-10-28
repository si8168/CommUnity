namespace CommUnity
{
    public partial class App : Application
    {
        public App()
        {
            InitializeComponent();
            Helpers.ThemePreviewHelper.InitializeMode();
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell());
        }
    }
}
