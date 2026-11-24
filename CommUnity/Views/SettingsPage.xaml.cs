using CommUnity.Helpers;
using CommUnity.Services;
using System.Net;

namespace CommUnity.Views;

public partial class SettingsPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly NotificationRegistrationService? _notificationRegistration;

    public SettingsPage(
        DatabaseService databaseService,
        NotificationRegistrationService notificationRegistration)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _notificationRegistration = notificationRegistration;
        BindableLayout.SetItemsSource(ThemeSamples, ThemePreviewHelper.Previews);
        DarkModeSwitch.IsToggled = ThemePreviewHelper.IsDarkMode;
        DarkModeSwitch.Toggled += OnDarkModeToggled;
        FirstPinPicker.ItemDisplayBinding = new Binding(nameof(NavigationDestination.Label));
        SecondPinPicker.ItemDisplayBinding = new Binding(nameof(NavigationDestination.Label));
        FirstPinPicker.SelectedIndexChanged += OnFirstPinChanged;
        SecondPinPicker.SelectedIndexChanged += OnSecondPinChanged;
    }

    public SettingsPage(DatabaseService databaseService)
        : this(databaseService, null!)
    {
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var isGuest = UserSession.IsGuest;
        GuestAccountActions.IsVisible = isGuest;
        SignedInAccountActions.IsVisible = !isGuest;
        GuestThemeLock.IsVisible = isGuest;
        GuestNavigationLock.IsVisible = isGuest;
        ThemeSamples.IsEnabled = !isGuest;
        NavigationPins.IsEnabled = !isGuest;

        bool pushEnabled = Preferences.Get("PushNotificationsEnabled", true);
        NotificationsSwitch.IsToggled = pushEnabled;

        if (!isGuest && UserSession.CurrentUser != null && _notificationRegistration != null)
        {
            if (pushEnabled)
            {
                if (string.IsNullOrWhiteSpace(Preferences.Get("CurrentFcmToken", string.Empty)))
                {
                    await _notificationRegistration.RegisterDeviceTokenAsync(UserSession.CurrentUser.Id);
                }
            }
            else
            {
                await _notificationRegistration.UnregisterDeviceTokenAsync(UserSession.CurrentUser.Id);
            }
        }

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

    private async void OnPushNotificationsToggled(object? sender, ToggledEventArgs e)
    {
        Preferences.Set("PushNotificationsEnabled", e.Value);

        if (UserSession.IsGuest || UserSession.CurrentUser == null || _notificationRegistration == null)
            return;

        try
        {
            if (e.Value)
                await _notificationRegistration.RegisterDeviceTokenAsync(UserSession.CurrentUser.Id);
            else
                await _notificationRegistration.UnregisterDeviceTokenAsync(UserSession.CurrentUser.Id);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Exception toggling push notifications: {ex.Message}");
        }
    }

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Log Out", "Are you sure you want to log out?", "Yes", "No");
        if (confirm)
        {
            if (UserSession.CurrentUser != null && _notificationRegistration != null)
                await _notificationRegistration.UnregisterDeviceTokenAsync(UserSession.CurrentUser.Id);

            await _databaseService.SignOutAsync();
            UserSession.SignOut();
            await Shell.Current.GoToAsync("//LoginPage");
        }
    }

    private async void OnDeleteAccountClicked(object sender, EventArgs e)
    {
        if (UserSession.IsGuest || sender is not Button button || !button.IsEnabled)
            return;

        button.IsEnabled = false;
        try
        {
            bool confirm = await DisplayAlert("Delete Account",
                "Permanently delete your account? You won't be able to sign in again. Existing posts and messages will stay and may show your email.",
                "Delete account", "Keep account");
            if (!confirm) return;

            try
            {
                await _databaseService.DeleteAccountAsync();
            }
            catch (Exception)
            {
                await DisplayAlert("Account not deleted", "Could not delete your account. Please try again.", "OK");
                return;
            }

            UserSession.SignOut();
            await DisplayAlert("Account Deleted", "Your account has been removed.", "OK");
            await Shell.Current.GoToAsync("//LoginPage");
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private async void OnTestEmailClicked(object sender, EventArgs e)
    {
        TestEmailButton.IsEnabled = false;
        try
        {
            var status = await _databaseService.SendTestEmailNotificationAsync();
            var message = status switch
            {
                HttpStatusCode.NoContent => "A test email was sent to your account address.",
                HttpStatusCode.ServiceUnavailable => "The server's SMTP settings are missing or invalid.",
                HttpStatusCode.BadGateway => "The SMTP provider rejected or could not deliver the email. Check the server logs and provider settings.",
                HttpStatusCode.Unauthorized => "Please sign in before sending a test email.",
                HttpStatusCode.NotFound => "The email endpoint is not deployed on the server yet.",
                HttpStatusCode.TooManyRequests => "Please wait before sending another test email.",
                null => "Could not reach the server. Check your connection and try again.",
                _ => "Could not send the test email. Please try again later."
            };
            await DisplayAlert(status == HttpStatusCode.NoContent ? "Email sent" : "Email not sent", message, "OK");
        }
        finally
        {
            TestEmailButton.IsEnabled = true;
        }
    }

    private async void OnEmailAlertsToggled(object? sender, ToggledEventArgs e)
    {
        if (UserSession.IsGuest)
            return;

        try
        {
            string userEmail = UserSession.CurrentUser?.Email ?? string.Empty;
            if (string.IsNullOrEmpty(userEmail))
                return;

            bool success = await _databaseService.UpdateEmailPreferencesAsync(userEmail, e.Value);
            if (!success)
            {
                System.Diagnostics.Debug.WriteLine("Failed to sync email preference with backend.");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Exception toggling email alerts: {ex.Message}");
        }
    }
}
