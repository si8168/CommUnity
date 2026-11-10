namespace CommUnity.Controls;

public partial class NavigationMenu : ContentView
{
    private string? _firstPinRoute;
    private string? _secondPinRoute;
    private bool? _wasGuest;
    private bool? _wasAdmin;

    public event EventHandler<string>? DestinationSelected;

    public NavigationMenu()
    {
        InitializeComponent();
        Refresh();
    }

    public void Refresh()
    {
        var firstRoute = NavigationPinService.FirstPin.Route;
        var secondRoute = NavigationPinService.SecondPin.Route;
        if (_firstPinRoute == firstRoute && _secondPinRoute == secondRoute &&
            _wasGuest == UserSession.IsGuest && _wasAdmin == UserSession.IsAdmin)
            return;

        _firstPinRoute = firstRoute;
        _secondPinRoute = secondRoute;
        _wasGuest = UserSession.IsGuest;
        _wasAdmin = UserSession.IsAdmin;
        var available = NavigationPinService.VisibleDestinations
            .Where(destination => destination.Route != "Settings" &&
                                  destination.Route != firstRoute &&
                                  destination.Route != secondRoute)
            .ToList();
        BindableLayout.SetItemsSource(AvailableDestinations, available);

        var settingsAvailable = firstRoute != "Settings" && secondRoute != "Settings";
        SettingsDivider.IsVisible = settingsAvailable && available.Count > 0;
        SettingsButton.IsVisible = settingsAvailable;
    }

    private void OnDestinationClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: string route } &&
            NavigationPinService.IsAvailableToCurrentUser(route))
            DestinationSelected?.Invoke(this, route);
    }
}
