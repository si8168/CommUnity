using CommUnity.Helpers;

namespace CommUnity.Views;

public partial class SettingsPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public SettingsPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        BindableLayout.SetItemsSource(ThemeSamples, ThemePreviewHelper.Previews);
        DarkModeSwitch.IsToggled = ThemePreviewHelper.IsDarkMode;
        DarkModeSwitch.Toggled += OnDarkModeToggled;
        FirstPinPicker.ItemDisplayBinding = new Binding(nameof(NavigationDestination.Label));
        SecondPinPicker.ItemDisplayBinding = new Binding(nameof(NavigationDestination.Label));
        FirstPinPicker.SelectedIndexChanged += OnFirstPinChanged;
        SecondPinPicker.SelectedIndexChanged += OnSecondPinChanged;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var isGuest = UserSession.IsGuest;
        GuestAccountActions.IsVisible = isGuest;
        SignedInAccountActions.IsVisible = !isGuest;
        GuestThemeLock.IsVisible = isGuest;
        GuestNavigationLock.IsVisible = isGuest;
        ThemeSamples.IsEnabled = !isGuest;
        NavigationPins.IsEnabled = !isGuest;

        var destinations = NavigationPinService.VisibleDestinations.ToList();
        FirstPinPicker.ItemsSource = destinations;
        SecondPinPicker.ItemsSource = destinations;
        FirstPinPicker.SelectedItem = NavigationPinService.FirstPin;
        SecondPinPicker.SelectedItem = NavigationPinService.SecondPin;
    }

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//LoginPage");
    }

    private void OnDarkModeToggled(object? sender, ToggledEventArgs e)
    {
        ThemePreviewHelper.SetDarkMode(e.Value);
    }

    private void OnThemeClicked(object? sender, EventArgs e)
    {
        if (UserSession.IsGuest)
            return;

        if (sender is Button { CommandParameter: Theme theme })
            ThemePreviewHelper.SelectTheme(theme);
    }

    private async void OnSignupClicked(object sender, EventArgs e)
    {
        // Put registration above Login so its back and success actions return there.
        await Shell.Current.GoToAsync("//LoginPage");
        await Shell.Current.GoToAsync("SignupPage");
    }

    private void OnFirstPinChanged(object? sender, EventArgs e)
    {
        if (UserSession.IsGuest)
            return;

        if (FirstPinPicker.SelectedItem is NavigationDestination destination)
            NavigationPinService.SetFirstPin(destination);
    }

    private void OnSecondPinChanged(object? sender, EventArgs e)
    {
        if (UserSession.IsGuest)
            return;

        if (SecondPinPicker.SelectedItem is NavigationDestination destination)
            NavigationPinService.SetSecondPin(destination);
    }

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Log Out", "Are you sure you want to log out?", "Yes", "No");
        if (confirm)
        {
            await _databaseService.SignOutAsync();
            UserSession.SignOut();
            await Shell.Current.GoToAsync("//LoginPage");
        }
    }

    private async void OnDeleteAccountClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Delete Account", "Are you sure you want to delete your account? This action cannot be undone.", "Yes", "No");
        if (confirm)
        {
            // TODO: Implement account deletion logic (clear local DB / reset state)
            await DisplayAlert("Account Deleted", "Your account has been removed.", "OK");
            await Shell.Current.GoToAsync("//LoginPage");
        }
    }

    private async void OnTestEmailClicked(object sender, EventArgs e)
    {
        var databaseService = Handler.MauiContext.Services.GetRequiredService<DatabaseService>();

        // Use the current logged-in user's email or a test address
        string userEmail = UserSession.CurrentUser?.Email ?? "test@example.com";

        bool success = await databaseService.SendTestEmailNotificationAsync(
            userEmail,
            "CommUnity Test Notification",
            "Hello! This is a test email dispatched from your CommUnity app via the backend server."
        );

        if (success)
            await DisplayAlert("Success", $"Test email successfully sent to {userEmail}!", "OK");
        else
            await DisplayAlert("Notice", "Could not dispatch email. Check backend endpoint status or server SMTP configuration.", "OK");
    }

}
