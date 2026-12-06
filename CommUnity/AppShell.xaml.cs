using Microsoft.Extensions.DependencyInjection;
using CommUnity.Services;

namespace CommUnity
{
    public partial class AppShell : Shell
    {
        private readonly DatabaseService _databaseService;
        private readonly BackgroundDataSyncService _backgroundSync;
        private Controls.NavigationBar? _navigationBar;
        private Controls.NavigationMenu? _navigationMenu;
        private Grid? _navigationMenuOverlay;

        public AppShell(DatabaseService databaseService, BackgroundDataSyncService backgroundSync,
            IServiceProvider services)
        {
            _databaseService = databaseService;
            _backgroundSync = backgroundSync;
            InitializeComponent();
            CachePage<Views.LoginPage>(LoginContent, services);
            CachePage<Views.Home>(HomeContent, services);
            CachePage<Views.MapPage>(MapContent, services);
            CachePage<Views.MessagesPage>(MessagesContent, services);
            CachePage<Views.SettingsPage>(SettingsContent, services);
            CachePage<Views.ProfilePage>(ProfileContent, services);
            CachePage<Views.NotificationsPage>(NotificationsContent, services);
            CachePage<Views.CareRequestsPage>(CareRequestsContent, services);
            CachePage<Views.VolunteerTasksPage>(VolunteerTasksContent, services);
            CachePage<Views.ReportIssuePage>(ReportIssueContent, services);
            CachePage<Views.AboutPage>(AboutContent, services);
            CachePage<Views.AdminPanel>(AdminPanelContent, services);

            // Shell route registrations for app-wide navigation
            Routing.RegisterRoute("SignupPage", typeof(Views.Signup));
            Routing.RegisterRoute(nameof(Views.ReportsPage), typeof(Views.ReportsPage));
            Routing.RegisterRoute(nameof(Views.ReportDetailsPage), typeof(Views.ReportDetailsPage));
            Routing.RegisterRoute(nameof(Views.CreateCareRequestPage), typeof(Views.CreateCareRequestPage));
            Routing.RegisterRoute(nameof(Views.CareRequestDetailsPage), typeof(Views.CareRequestDetailsPage));
            Routing.RegisterRoute(nameof(Views.CreateVolunteerTaskPage), typeof(Views.CreateVolunteerTaskPage));
            Routing.RegisterRoute(nameof(Views.TaskDetailsPage), typeof(Views.TaskDetailsPage));

            Loaded += (_, _) => AddNavigationBar();
            Loaded += RestoreSessionOnLaunch;
            Navigating += OnNavigating;
            Navigated += (_, _) => AddNavigationBar();
            Helpers.ThemePreviewHelper.ThemeChanged += AddNavigationBar;
        }

        private static void CachePage<TPage>(ShellContent content, IServiceProvider services)
            where TPage : ContentPage
        {
            TPage? page = null;
            var generation = -1;
            content.ContentTemplate = new DataTemplate(() =>
            {
                if (page is null || generation != UserSession.Generation)
                {
                    page = services.GetRequiredService<TPage>();
                    generation = UserSession.Generation;
                }
                return page;
            });
        }

        private async void RestoreSessionOnLaunch(object? sender, EventArgs e)
        {
            Loaded -= RestoreSessionOnLaunch;
            CommUnity.Shared.Models.User? user = null;
            try
            {
                user = await _databaseService.RestoreSessionAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Session restore] {ex.Message}");
            }

            if (user is not null)
            {
                UserSession.SignIn(user);
                _backgroundSync.RequestSync();
                await GoToAsync("//MainPage");
            }
            else
                await GoToAsync("//LoginPage");
        }

        private void OnNavigating(object? sender, ShellNavigatingEventArgs e)
        {
            var targetRoutes = e.Target.Location.OriginalString
                .Split(['/', '?'], StringSplitOptions.RemoveEmptyEntries);
            if (targetRoutes.Any(route => !NavigationPinService.IsAvailableToCurrentUser(route)))
                e.Cancel();
        }

        private void AddNavigationBar()
        {
            if (CurrentPage is not ContentPage page || page is Views.StartupPage or Views.LoginPage or Views.Signup)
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
            NavigationHost host;
            if (page.Content is NavigationHost existingHost)
            {
                host = existingHost;
            }
            else
            {
                var content = page.Content;
                page.Content = null;
                host = new NavigationHost();
                Grid.SetRow(content, 2);
                host.Children.Add(content);
                page.Content = host;
            }

            AttachNavigationBar(host);
            var isGalaxy = Helpers.ThemePreviewHelper.SelectedTheme.Name == "Galaxy";
            host.SetGalaxy(isGalaxy, page as Controls.ITopBarActionPage);
            Shell.SetNavBarIsVisible(page, !isGalaxy);
            _navigationBar!.RefreshForNavigation();
        }

        public void ShowPointsBanner(int delta, string sourceText)
        {
            if (delta == 0) return;
            AddNavigationBar();
            if (CurrentPage is ContentPage { Content: NavigationHost host })
                host.PointsBanner.Show(delta, sourceText);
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

            try
            {
                if (route.StartsWith("//"))
                {
                    await GoToAsync(route);
                }
                else
                {
                    try
                    {
                        await GoToAsync($"//{route}");
                    }
                    catch
                    {
                        await GoToAsync(route);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Navigation Error]: {ex.Message}");
            }
        }

        private void AttachNavigationBar(NavigationHost host)
        {
            if (_navigationBar is null || _navigationMenuOverlay is null ||
                ReferenceEquals(_navigationBar.Parent, host))
                return;

            DetachNavigationBar();
            Grid.SetRow(_navigationBar, 3);
            host.Children.Add(_navigationBar);
            Grid.SetRow(_navigationMenuOverlay, 2);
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
            private readonly RowDefinition _headerRow = new(new GridLength(0));
            public Controls.PointsBanner PointsBanner { get; } = new();
            private bool _galaxyImagesAdded;
            private readonly Controls.ProfileTitleView _galaxyHeader = new()
            {
                IsVisible = false,
                Margin = new Thickness(12, 0, 8, 0)
            };

            public NavigationHost()
            {
                RowDefinitions = new RowDefinitionCollection
                {
                    _headerRow,
                    new RowDefinition(new GridLength(8)),
                    new RowDefinition(GridLength.Star),
                    new RowDefinition(GridLength.Auto)
                };

                var galaxyScrim = new BoxView { InputTransparent = true };
                galaxyScrim.SetDynamicResource(BoxView.IsVisibleProperty, "ThemeGalaxyVisible");
                galaxyScrim.SetDynamicResource(BoxView.BackgroundColorProperty, "ThemeGalaxyScrimColor");
                Grid.SetRowSpan(galaxyScrim, 4);
                Children.Add(galaxyScrim);

                var headerDivider = new BoxView
                {
                    HeightRequest = 1,
                    Opacity = 0.4,
                    InputTransparent = true,
                    VerticalOptions = LayoutOptions.Start
                };
                headerDivider.SetDynamicResource(BoxView.BackgroundColorProperty, "ThemeBorderColor");
                Grid.SetRow(headerDivider, 1);
                Children.Add(headerDivider);

                var sparkles = new Controls.RainbowSparkleBackground();
                Grid.SetRow(sparkles, 2);
                Children.Add(sparkles);

                var ripples = new Controls.TidepoolRippleBackground { ZIndex = 1 };
                Grid.SetRow(ripples, 2);
                Children.Add(ripples);

                Grid.SetRow(_galaxyHeader, 0);
                Children.Add(_galaxyHeader);

                Grid.SetRow(PointsBanner, 2);
                Children.Add(PointsBanner);
            }

            public void SetGalaxy(bool isGalaxy, Controls.ITopBarActionPage? actionPage)
            {
                if (isGalaxy && !_galaxyImagesAdded)
                {
                    AddGalaxyImage("galaxy_background.png", "ThemeGalaxyDarkVisible");
                    AddGalaxyImage("galaxy_background_light.png", "ThemeGalaxyLightVisible");
                    _galaxyImagesAdded = true;
                }
                _headerRow.Height = new GridLength(isGalaxy ? 56 : 0);
                _galaxyHeader.IsVisible = isGalaxy;
                if (isGalaxy)
                    _galaxyHeader.Refresh(actionPage);
            }

            private void AddGalaxyImage(string source, string visibilityResource)
            {
                var image = new Image
                {
                    Source = source,
                    Aspect = Aspect.AspectFill,
                    InputTransparent = true
                };
                image.SetDynamicResource(Image.IsVisibleProperty, visibilityResource);
                Grid.SetRowSpan(image, 4);
                Children.Insert(0, image);
            }
        }
    }
}
