namespace CommUnity
{
    public partial class AppShell : Shell
    {
        private Controls.NavigationBar? _navigationBar;
        private Controls.NavigationMenu? _navigationMenu;
        private Grid? _navigationMenuOverlay;

        public AppShell()
        {
            InitializeComponent();
            Routing.RegisterRoute("SignupPage", typeof(Views.Signup));
            Routing.RegisterRoute(nameof(Views.ReportIssuePage), typeof(Views.ReportIssuePage));
            Routing.RegisterRoute(nameof(Views.CareRequestsPage), typeof(Views.CareRequestsPage));
            Routing.RegisterRoute(nameof(Views.CreateCareRequestPage), typeof(Views.CreateCareRequestPage));
            Routing.RegisterRoute(nameof(Views.CreateCareRequestPage), typeof(Views.CreateCareRequestPage));
            Loaded += (_, _) => AddNavigationBar();
            Navigating += OnNavigating;
            Navigated += (_, _) => AddNavigationBar();
        }

        private void OnNavigating(object? sender, ShellNavigatingEventArgs e)
        {
            if (!UserSession.IsGuest)
                return;

            var targetRoutes = e.Target.Location.OriginalString
                .Split(['/', '?'], StringSplitOptions.RemoveEmptyEntries);
            if (targetRoutes.Any(route => !NavigationPinService.IsAvailableToCurrentUser(route)))
                e.Cancel();
        }

        private void AddNavigationBar()
        {
            if (CurrentPage is not ContentPage page || page is Views.LoginPage or Views.Signup)
            {
                DetachNavigationBar();
                return;
            }

            if (page.Content is null)
                return;

            if (Shell.GetTitleView(page) is not Controls.ProfileTitleView titleView)
            {
                titleView = new Controls.ProfileTitleView();
                Shell.SetTitleView(page, titleView);
            }
            titleView.Refresh(page as Controls.ITopBarActionPage);

            EnsureNavigationControls();
            if (page.Content is NavigationHost existingHost)
            {
                AttachNavigationBar(existingHost);
            }
            else
            {
                var content = page.Content;
                page.Content = null;

                var host = new NavigationHost
                {
                    RowDefinitions = new RowDefinitionCollection
                    {
                        new RowDefinition(GridLength.Star),
                        new RowDefinition(GridLength.Auto)
                    }
                };
                var sparkles = new Controls.RainbowSparkleBackground();
                Grid.SetRow(sparkles, 0);
                host.Children.Add(sparkles);
                Grid.SetRow(content, 0);
                host.Children.Add(content);
                AttachNavigationBar(host);
                page.Content = host;
            }

            _navigationBar!.RefreshForNavigation();
        }

        private void EnsureNavigationControls()
        {
            if (_navigationBar is not null)
                return;

            _navigationBar = new Controls.NavigationBar();
            _navigationBar.MoreRequested += (_, _) =>
            {
                if (_navigationMenuOverlay is not null)
                {
                    if (!_navigationMenuOverlay.IsVisible)
                        _navigationMenu?.Refresh();
                    _navigationMenuOverlay.IsVisible = !_navigationMenuOverlay.IsVisible;
                }
            };

            _navigationMenu = new Controls.NavigationMenu();
            _navigationMenu.DestinationSelected += OnNavigationMenuDestinationSelected;

            var dismissArea = new BoxView
            {
                Color = Colors.Transparent,
                BackgroundColor = Colors.Transparent
            };
            dismissArea.GestureRecognizers.Add(new TapGestureRecognizer
            {
                Command = new Command(() => _navigationMenuOverlay!.IsVisible = false)
            });

            _navigationMenuOverlay = new Grid { IsVisible = false, ZIndex = 10 };
            _navigationMenuOverlay.Children.Add(dismissArea);
            _navigationMenuOverlay.Children.Add(_navigationMenu);
        }

        private async void OnNavigationMenuDestinationSelected(object? sender, string route)
        {
            if (_navigationMenuOverlay is not null)
                _navigationMenuOverlay.IsVisible = false;

            await GoToAsync($"//{route}");
        }

        private void AttachNavigationBar(NavigationHost host)
        {
            if (_navigationBar is null || _navigationMenuOverlay is null ||
                ReferenceEquals(_navigationBar.Parent, host))
                return;

            DetachNavigationBar();
            Grid.SetRow(_navigationBar, 1);
            host.Children.Add(_navigationBar);
            Grid.SetRow(_navigationMenuOverlay, 0);
            host.Children.Add(_navigationMenuOverlay);
        }

        private void DetachNavigationBar()
        {
            if (_navigationMenuOverlay is not null)
            {
                _navigationMenuOverlay.IsVisible = false;
                if (_navigationMenuOverlay.Parent is Grid overlayHost)
                    overlayHost.Children.Remove(_navigationMenuOverlay);
            }

            if (_navigationBar?.Parent is Grid previousHost)
                previousHost.Children.Remove(_navigationBar);
        }
        private sealed class NavigationHost : Grid
        {
        }
    }
}
