using CommUnity.Helpers;
using CommUnity.Services;
using System.Net;

namespace CommUnity.Views;

public partial class SettingsPage : ContentPage
{
    private const string UserThemeKeyPrefix = "CommUnity_UserTheme_v2_";
    private const string UserDarkModeKeyPrefix = "CommUnity_UserDarkMode_v2_";

    private readonly DatabaseService _databaseService;
    private readonly NotificationRegistrationService? _notificationRegistration;
    private bool _isLoadingPreferences;
    private bool _areCategoriesExpanded;
    private int _preferencesLoadVersion;
    private int _preferencesEditVersion;

    public SettingsPage(
        DatabaseService databaseService,
        NotificationRegistrationService notificationRegistration)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _notificationRegistration = notificationRegistration;
        for (var row = 0; row < (ThemePreviewHelper.Previews.Count + 3) / 4; row++)
            ThemeSamples.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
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

    private static string? GetUserScopeKey()
    {
        var user = UserSession.CurrentUser;
        if (user is null)
            return null;
        if (user.Id > 0)
            return $"id_{user.Id}";
        if (!string.IsNullOrWhiteSpace(user.Username))
            return $"user_{user.Username.Trim().ToLowerInvariant()}";
        return null;
    }

    public static void ApplyThemeForCurrentUser()
    {
        var defaultTheme = ThemePreviewHelper.Previews[0];
        var scope = GetUserScopeKey();
        if (scope is null)
        {
            ThemePreviewHelper.SelectTheme(defaultTheme);
            return;
        }

        string savedThemeName = Preferences.Default.Get($"{UserThemeKeyPrefix}{scope}", defaultTheme.Name);
        var match = ThemePreviewHelper.Previews.FirstOrDefault(t =>
            string.Equals(t.Name, savedThemeName, StringComparison.OrdinalIgnoreCase))
            ?? defaultTheme;

        if (!UnityPointsNotificationService.CanUseThemeForUser(UserSession.CurrentUser, match.Name, out _))
        {
            match = defaultTheme;
            Preferences.Default.Set($"{UserThemeKeyPrefix}{scope}", defaultTheme.Name);
        }

        ThemePreviewHelper.SelectTheme(match);

        if (Preferences.Default.ContainsKey($"{UserDarkModeKeyPrefix}{scope}"))
        {
            bool dark = Preferences.Default.Get($"{UserDarkModeKeyPrefix}{scope}", ThemePreviewHelper.IsDarkMode);
            ThemePreviewHelper.SetDarkMode(dark);
        }
    }

    private static void SaveThemeForCurrentUser(string themeName)
    {
        var scope = GetUserScopeKey();
        if (scope is null)
            return;

        Preferences.Default.Set($"{UserThemeKeyPrefix}{scope}", themeName);
    }

    private static void SaveDarkModeForCurrentUser(bool isDark)
    {
        var scope = GetUserScopeKey();
        if (scope is null)
            return;

        Preferences.Default.Set($"{UserDarkModeKeyPrefix}{scope}", isDark);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var loadVersion = ++_preferencesLoadVersion;
        var sessionGeneration = UserSession.Generation;
        var isGuest = UserSession.IsGuest;
        GuestAccountActions.IsVisible = isGuest;
        SignedInAccountActions.IsVisible = !isGuest;
        GuestThemeLock.IsVisible = isGuest;
        GuestNavigationLock.IsVisible = isGuest;
        ThemeSamples.IsEnabled = !isGuest;
        NavigationPins.IsEnabled = !isGuest;
        SetCategorySwitchesEnabled(!isGuest);

        _isLoadingPreferences = true;
        try
        {
            ApplyThemeForCurrentUser();
            DarkModeSwitch.IsToggled = ThemePreviewHelper.IsDarkMode;

            bool pushEnabled = Preferences.Get("PushNotificationsEnabled", true);
            bool emailEnabled = Preferences.Get("EmailNotificationsEnabled", true);
            NotificationsSwitch.IsToggled = pushEnabled;
            EmailAlertsSwitch.IsToggled = emailEnabled;

            var prefs = new DatabaseService.NotificationPreferencesDto(
                MessagesPushEnabled: Preferences.Get("Pref_MessagesPushEnabled", true),
                MessagesEmailEnabled: Preferences.Get("Pref_MessagesEmailEnabled", true),
                CareRequestsPushEnabled: Preferences.Get("Pref_CareRequestsPushEnabled", true),
                CareRequestsEmailEnabled: Preferences.Get("Pref_CareRequestsEmailEnabled", true),
                VolunteerTasksPushEnabled: Preferences.Get("Pref_VolunteerTasksPushEnabled", true),
                VolunteerTasksEmailEnabled: Preferences.Get("Pref_VolunteerTasksEmailEnabled", true),
                ReportsPushEnabled: Preferences.Get("Pref_ReportsPushEnabled", true),
                ReportsEmailEnabled: Preferences.Get("Pref_ReportsEmailEnabled", true));

            ApplyPreferencesToSwitches(prefs);
            UpdateNotificationVisibility();
            var destinations = NavigationPinService.VisibleDestinations.ToList();
            FirstPinPicker.ItemsSource = destinations;
            SecondPinPicker.ItemsSource = destinations;
            FirstPinPicker.SelectedItem = NavigationPinService.FirstPin;
            SecondPinPicker.SelectedItem = NavigationPinService.SecondPin;
        }
        finally
        {
            _isLoadingPreferences = false;
        }

        if (isGuest)
            return;

        var editVersion = _preferencesEditVersion;
        var remotePrefs = await _databaseService.GetNotificationPreferencesAsync();
        if (remotePrefs != null && loadVersion == _preferencesLoadVersion &&
            sessionGeneration == UserSession.Generation && editVersion == _preferencesEditVersion &&
            Shell.Current.CurrentPage == this)
        {
            _isLoadingPreferences = true;
            try
            {
                ApplyPreferencesToSwitches(remotePrefs);
                SavePreferencesLocally(remotePrefs);
            }
            finally
            {
                _isLoadingPreferences = false;
            }
        }

        var currentUser = UserSession.CurrentUser;
        if (loadVersion == _preferencesLoadVersion && sessionGeneration == UserSession.Generation &&
            Preferences.Get("PushNotificationsEnabled", true) && currentUser != null &&
            _notificationRegistration != null &&
            string.IsNullOrWhiteSpace(Preferences.Get("CurrentFcmToken", string.Empty)))
            await _notificationRegistration.RegisterDeviceTokenAsync(currentUser.Id);
    }

    private void OnToggleCategoriesClicked(object? sender, EventArgs e)
    {
        _areCategoriesExpanded = !_areCategoriesExpanded;
        UpdateNotificationVisibility();
    }

    private void UpdateNotificationVisibility()
    {
        bool pushEnabled = NotificationsSwitch.IsToggled;
        bool emailEnabled = EmailAlertsSwitch.IsToggled;
        bool anyMasterEnabled = pushEnabled || emailEnabled;

        ToggleCategoriesButton.IsVisible = anyMasterEnabled;
        if (!anyMasterEnabled)
        {
            _areCategoriesExpanded = false;
        }

        CategoryPreferencesContainer.IsVisible = anyMasterEnabled && _areCategoriesExpanded;
        ToggleCategoriesButton.Text = _areCategoriesExpanded
            ? "Hide notification categories ▴"
            : "Customize notification categories ▾";

        MessagesPushRow.IsVisible = pushEnabled;
        CareRequestsPushRow.IsVisible = pushEnabled;
        VolunteerTasksPushRow.IsVisible = pushEnabled;
        ReportsPushRow.IsVisible = pushEnabled;

        MessagesEmailRow.IsVisible = emailEnabled;
        CareRequestsEmailRow.IsVisible = emailEnabled;
        VolunteerTasksEmailRow.IsVisible = emailEnabled;
        ReportsEmailRow.IsVisible = emailEnabled;
        TestEmailContainer.IsVisible = emailEnabled;
    }

    private void SetCategorySwitchesEnabled(bool enabled)
    {
        NotificationsSwitch.IsEnabled = enabled;
        EmailAlertsSwitch.IsEnabled = enabled;
        ToggleCategoriesButton.IsEnabled = enabled;
        MessagesPushSwitch.IsEnabled = enabled;
        MessagesEmailSwitch.IsEnabled = enabled;
        CareRequestsPushSwitch.IsEnabled = enabled;
        CareRequestsEmailSwitch.IsEnabled = enabled;
        VolunteerTasksPushSwitch.IsEnabled = enabled;
        VolunteerTasksEmailSwitch.IsEnabled = enabled;
        ReportsPushSwitch.IsEnabled = enabled;
        ReportsEmailSwitch.IsEnabled = enabled;
    }

    private void ApplyPreferencesToSwitches(DatabaseService.NotificationPreferencesDto prefs)
    {
        MessagesPushSwitch.IsToggled = prefs.MessagesPushEnabled;
        MessagesEmailSwitch.IsToggled = prefs.MessagesEmailEnabled;
        CareRequestsPushSwitch.IsToggled = prefs.CareRequestsPushEnabled;
        CareRequestsEmailSwitch.IsToggled = prefs.CareRequestsEmailEnabled;
        VolunteerTasksPushSwitch.IsToggled = prefs.VolunteerTasksPushEnabled;
        VolunteerTasksEmailSwitch.IsToggled = prefs.VolunteerTasksEmailEnabled;
        ReportsPushSwitch.IsToggled = prefs.ReportsPushEnabled;
        ReportsEmailSwitch.IsToggled = prefs.ReportsEmailEnabled;
    }

    private DatabaseService.NotificationPreferencesDto ReadPreferencesFromSwitches() =>
        new(
            MessagesPushEnabled: NotificationsSwitch.IsToggled && MessagesPushSwitch.IsToggled,
            MessagesEmailEnabled: EmailAlertsSwitch.IsToggled && MessagesEmailSwitch.IsToggled,
            CareRequestsPushEnabled: NotificationsSwitch.IsToggled && CareRequestsPushSwitch.IsToggled,
            CareRequestsEmailEnabled: EmailAlertsSwitch.IsToggled && CareRequestsEmailSwitch.IsToggled,
            VolunteerTasksPushEnabled: NotificationsSwitch.IsToggled && VolunteerTasksPushSwitch.IsToggled,
            VolunteerTasksEmailEnabled: EmailAlertsSwitch.IsToggled && VolunteerTasksEmailSwitch.IsToggled,
            ReportsPushEnabled: NotificationsSwitch.IsToggled && ReportsPushSwitch.IsToggled,
            ReportsEmailEnabled: EmailAlertsSwitch.IsToggled && ReportsEmailSwitch.IsToggled);

    private static void SavePreferencesLocally(DatabaseService.NotificationPreferencesDto prefs)
    {
        Preferences.Set("Pref_MessagesPushEnabled", prefs.MessagesPushEnabled);
        Preferences.Set("Pref_MessagesEmailEnabled", prefs.MessagesEmailEnabled);
        Preferences.Set("Pref_CareRequestsPushEnabled", prefs.CareRequestsPushEnabled);
        Preferences.Set("Pref_CareRequestsEmailEnabled", prefs.CareRequestsEmailEnabled);
        Preferences.Set("Pref_VolunteerTasksPushEnabled", prefs.VolunteerTasksPushEnabled);
        Preferences.Set("Pref_VolunteerTasksEmailEnabled", prefs.VolunteerTasksEmailEnabled);
        Preferences.Set("Pref_ReportsPushEnabled", prefs.ReportsPushEnabled);
        Preferences.Set("Pref_ReportsEmailEnabled", prefs.ReportsEmailEnabled);
    }

    private async Task SyncPreferencesToServerAsync()
    {
        if (UserSession.IsGuest)
            return;

        var prefs = ReadPreferencesFromSwitches();
        SavePreferencesLocally(prefs);

        try
        {
            var updated = await _databaseService.UpdateNotificationPreferencesAsync(prefs);
            if (updated == null)
            {
                System.Diagnostics.Debug.WriteLine("Failed to sync category notification preferences with backend.");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Exception syncing notification preferences: {ex.Message}");
        }
    }

    private async void OnCategoryPreferenceToggled(object? sender, ToggledEventArgs e)
    {
        if (_isLoadingPreferences || UserSession.IsGuest)
            return;

        _preferencesEditVersion++;
        await SyncPreferencesToServerAsync();
    }

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//LoginPage");
    }

    private void OnDarkModeToggled(object? sender, ToggledEventArgs e)
    {
        ThemePreviewHelper.SetDarkMode(e.Value);
        if (!_isLoadingPreferences && !UserSession.IsGuest)
            SaveDarkModeForCurrentUser(e.Value);
    }

    private async void OnThemeClicked(object sender, EventArgs e)
    {
        if (UserSession.IsGuest)
            return;

        if (sender is Button { CommandParameter: Theme theme })
        {
            if (!UnityPointsNotificationService.CanUseThemeForUser(UserSession.CurrentUser, theme.Name, out int requiredPoints))
            {
                int currentPoints = UnityPointsNotificationService.GetBalanceForUser(UserSession.CurrentUser);
                int needed = Math.Max(0, requiredPoints - currentPoints);
                await DisplayAlert(
                    "Theme Locked 🔒",
                    $"{theme.Name} requires {requiredPoints} Unity Points. You currently have {currentPoints} Unity Points ({needed} more needed).",
                    "Got it");
                return;
            }

            ThemePreviewHelper.SelectTheme(theme);
            SaveThemeForCurrentUser(theme.Name);
        }
    }

    private async void OnSignupClicked(object sender, EventArgs e)
    {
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
        if (_isLoadingPreferences)
            return;

        _preferencesEditVersion++;
        Preferences.Set("PushNotificationsEnabled", e.Value);
        UpdateNotificationVisibility();

        if (UserSession.IsGuest || UserSession.CurrentUser == null || _notificationRegistration == null)
            return;

        try
        {
            if (e.Value)
                await _notificationRegistration.RegisterDeviceTokenAsync(UserSession.CurrentUser.Id);
            else
                await _notificationRegistration.UnregisterDeviceTokenAsync(UserSession.CurrentUser.Id);

            await SyncPreferencesToServerAsync();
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
            ApplyThemeForCurrentUser();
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
            ApplyThemeForCurrentUser();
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
        if (_isLoadingPreferences)
            return;

        _preferencesEditVersion++;
        Preferences.Set("EmailNotificationsEnabled", e.Value);
        UpdateNotificationVisibility();

        if (UserSession.IsGuest)
            return;

        try
        {
            string userEmail = UserSession.CurrentUser?.Email ?? string.Empty;
            if (!string.IsNullOrEmpty(userEmail))
            {
                bool success = await _databaseService.UpdateEmailPreferencesAsync(userEmail, e.Value);
                if (!success)
                {
                    System.Diagnostics.Debug.WriteLine("Failed to sync email preference with backend.");
                }
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Exception toggling email alerts: {ex.Message}");
        }

        await SyncPreferencesToServerAsync();
    }
}

