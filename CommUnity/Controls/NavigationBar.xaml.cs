namespace CommUnity.Controls;

public partial class NavigationBar : ContentView
{
    public event EventHandler? MoreRequested;

    private bool? _homeSelected;
    private bool? _firstPinSelected;
    private bool? _secondPinSelected;
    private bool? _moreSelected;

    public NavigationBar()
    {
        InitializeComponent();
        NavigationPinService.PinsChanged += OnPinsChanged;
    }

    public void RefreshForNavigation()
    {
        UpdatePinnedButtons();
        ReportButton.IsEnabled = !UserSession.IsGuest;
        ReportLockOverlay.IsVisible = UserSession.IsGuest;
        ReportLabel.IsVisible = !UserSession.IsGuest;
        ReportGuestSymbol.IsVisible = UserSession.IsGuest;
    }

    private void OnPinsChanged(object? sender, EventArgs e) => UpdatePinnedButtons();

    private void UpdatePinnedButtons()
    {
        var firstPin = NavigationPinService.FirstPin;
        var secondPin = NavigationPinService.SecondPin;

        FirstPinLabel.Text = firstPin.BarLabel;
        SecondPinLabel.Text = secondPin.BarLabel;
        FirstPinIcon.Icon = firstPin.Route;
        SecondPinIcon.Icon = secondPin.Route;

        var currentRoute = Shell.Current?.CurrentState?.Location.OriginalString
            .Split('/').LastOrDefault()?.Split('?')[0];
        var firstPinSelected = currentRoute == firstPin.Route;
        var secondPinSelected = !firstPinSelected && currentRoute == secondPin.Route;
        SetTileSelected(HomeTile, HomeLabel, HomeIcon, currentRoute == "MainPage", ref _homeSelected);
        SetTileSelected(FirstPinTile, FirstPinLabel, FirstPinIcon, firstPinSelected, ref _firstPinSelected);
        SetTileSelected(SecondPinTile, SecondPinLabel, SecondPinIcon, secondPinSelected, ref _secondPinSelected);
        SetTileSelected(MoreTile, MoreLabel, MoreIcon,
            !firstPinSelected && !secondPinSelected &&
            NavigationPinService.VisibleDestinations.Any(destination => destination.Route == currentRoute),
            ref _moreSelected);
    }

    private static void SetTileSelected(Border tile, Label label, NavigationIcon icon, bool selected, ref bool? previous)
    {
        if (previous == selected)
            return;

        previous = selected;
        tile.SetDynamicResource(BackgroundColorProperty,
            selected ? "NavigationSelectedTileColor" : "NavigationTileColor");
        label.SetDynamicResource(Label.TextColorProperty,
            selected ? "NavigationSelectedTextColor" : "NavigationTextColor");
        icon.SetDynamicResource(NavigationIcon.IconColorProperty,
            selected ? "NavigationSelectedTextColor" : "NavigationTextColor");
    }

    private async void OnHomeClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//MainPage");

    private async void OnFirstPinClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync($"//{NavigationPinService.FirstPin.Route}");

    private async void OnReportClicked(object sender, EventArgs e)
    {
        if (UserSession.IsGuest)
            return;

        if (Shell.Current.CurrentPage is not Views.ReportIssuePage)
            await Shell.Current.GoToAsync(nameof(Views.ReportIssuePage));
    }

    private async void OnSecondPinClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync($"//{NavigationPinService.SecondPin.Route}");

    private void OnMoreClicked(object sender, EventArgs e) =>
        MoreRequested?.Invoke(this, EventArgs.Empty);
}
