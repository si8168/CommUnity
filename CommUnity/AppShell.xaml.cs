namespace CommUnity
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute(nameof(Views.ReportIssuePage), typeof(Views.ReportIssuePage));
            Routing.RegisterRoute(nameof(Views.CareRequestsPage), typeof(Views.CareRequestsPage));
            Routing.RegisterRoute(nameof(Views.CreateCareRequestPage), typeof(Views.CreateCareRequestPage));
        }
    }
}