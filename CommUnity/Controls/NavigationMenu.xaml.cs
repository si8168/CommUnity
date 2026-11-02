namespace CommUnity.Controls;

public partial class NavigationMenu : ContentView
{
    private string? _firstPinRoute;
    private string? _secondPinRoute;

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
        if (_firstPinRoute == firstRoute && _secondPinRoute == secondRoute)
            return;

        _firstPinRoute = firstRoute;
        _secondPinRoute = secondRoute;
        var available = NavigationPinService.Destinations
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
        if (sender is Button { CommandParameter: string route })
            DestinationSelected?.Invoke(this, route);
    }
}
