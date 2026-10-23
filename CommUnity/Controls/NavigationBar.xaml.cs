namespace CommUnity.Controls;

public partial class NavigationBar : ContentView
{
    public NavigationBar()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            UpdatePinnedButtons();
            NavigationPinService.PinsChanged += OnPinsChanged;
        };
        Unloaded += (_, _) => NavigationPinService.PinsChanged -= OnPinsChanged;
    }

    private void OnPinsChanged(object? sender, EventArgs e) => UpdatePinnedButtons();

    private void UpdatePinnedButtons()
    {
        FirstPinnedButton.Text = NavigationPinService.FirstPin.BarLabel;
        SecondPinnedButton.Text = NavigationPinService.SecondPin.BarLabel;
    }

    private async void OnHomeClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//MainPage");

    private async void OnFirstPinClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync($"//{NavigationPinService.FirstPin.Route}");

    private async void OnReportClicked(object sender, EventArgs e)
    {
        if (Shell.Current.CurrentPage is not Views.ReportIssuePage)
            await Shell.Current.GoToAsync(nameof(Views.ReportIssuePage));
    }

    private async void OnSecondPinClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync($"//{NavigationPinService.SecondPin.Route}");

    private void OnMoreClicked(object sender, EventArgs e) =>
        MoreMenu.IsVisible = !MoreMenu.IsVisible;

    private async Task NavigateFromMoreAsync(string route)
    {
        MoreMenu.IsVisible = false;
        await Shell.Current.GoToAsync($"//{route}");
    }

    private async void OnProfileClicked(object sender, EventArgs e) =>
        await NavigateFromMoreAsync("Profile");

    private async void OnNotificationsClicked(object sender, EventArgs e) =>
        await NavigateFromMoreAsync("Notifications");

    private async void OnCareRequestsClicked(object sender, EventArgs e) =>
        await NavigateFromMoreAsync("CareRequests");

    private async void OnCreateCareRequestClicked(object sender, EventArgs e)
    {
        MoreMenu.IsVisible = false;
        await Shell.Current.GoToAsync(nameof(Views.CreateCareRequestPage));
    }

    private async void OnVolunteerTasksClicked(object sender, EventArgs e) =>
        await NavigateFromMoreAsync("VolunteerTasks");

    private async void OnAboutClicked(object sender, EventArgs e) =>
        await NavigateFromMoreAsync("About");

    private async void OnSettingsClicked(object sender, EventArgs e) =>
        await NavigateFromMoreAsync("Settings");
}
