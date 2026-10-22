namespace CommUnity
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute(nameof(Views.ReportIssuePage), typeof(Views.ReportIssuePage));
        }
    }
}
