namespace CommUnity
{
    public partial class AppShell : Shell
    {
        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute("SignupPage", typeof(Views.Signup));
            Routing.RegisterRoute(nameof(Views.ReportIssuePage), typeof(Views.ReportIssuePage));
            Routing.RegisterRoute(nameof(Views.CreateCareRequestPage), typeof(Views.CreateCareRequestPage));
            Loaded += (_, _) => AddNavigationBar();
            Navigated += (_, _) => AddNavigationBar();
        }

        private void AddNavigationBar()
        {
            if (CurrentPage is not ContentPage page || page is Views.LoginPage or Views.Signup)
                return;

            if (page.Content is null ||
                page.Content is Grid existing && existing.Children.Any(child => child is Controls.NavigationBar))
                return;

            var content = page.Content;
            page.Content = null;

            var layout = new Grid
            {
                RowDefinitions = new RowDefinitionCollection
                {
                    new RowDefinition(GridLength.Star),
                    new RowDefinition(GridLength.Auto)
                }
            };
            Grid.SetRow(content, 0);
            layout.Children.Add(content);

            var navigationBar = new Controls.NavigationBar();
            Grid.SetRow(navigationBar, 1);
            layout.Children.Add(navigationBar);
            page.Content = layout;
        }
    }
}
