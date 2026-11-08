namespace CommUnity
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute(nameof(Views.ReportIssuePage), typeof(Views.ReportIssuePage));
            Routing.RegisterRoute(nameof(Views.TaskDetailsPage), typeof(Views.TaskDetailsPage));
            Routing.RegisterRoute(nameof(Views.VolunteerTasksPage), typeof(Views.VolunteerTasksPage));
            Routing.RegisterRoute(nameof(Views.CareRequestsPage), typeof(Views.CareRequestsPage));
            Routing.RegisterRoute(nameof(Views.LoginPage), typeof(Views.LoginPage));
            Routing.RegisterRoute(nameof(Views.Signup), typeof(Views.Signup));
            Routing.RegisterRoute(nameof(Views.ReportsPage), typeof(Views.ReportsPage));
            Routing.RegisterRoute(nameof(Views.ReportDetailsPage), typeof(Views.ReportDetailsPage));
            Routing.RegisterRoute(nameof(Views.CreateVolunteerTaskPage), typeof(Views.CreateVolunteerTaskPage));
        }
    }
}
