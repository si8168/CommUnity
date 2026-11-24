using CommUnity.Services;

namespace CommUnity.Views;

public partial class LoginPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly BackgroundDataSyncService _backgroundSync;
    private readonly NotificationRegistrationService? _notificationRegistration;
    private bool _submitting;

    public LoginPage(
        DatabaseService databaseService,
        BackgroundDataSyncService backgroundSync,
        NotificationRegistrationService notificationRegistration)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _backgroundSync = backgroundSync;
        _notificationRegistration = notificationRegistration;
    }

    public LoginPage(DatabaseService databaseService, BackgroundDataSyncService backgroundSync)
        : this(databaseService, backgroundSync, null!)
    {
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        PasswordEntry.Text = string.Empty;
        PasswordEntry.IsPassword = true;
        PasswordToggle.Text = "Show";
        ErrorLabel.IsVisible = false;
    }

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        if (_submitting) return;
        ErrorLabel.IsVisible = false;
        var email = EmailEntry.Text?.Trim() ?? string.Empty;
        var password = PasswordEntry.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ShowError("Enter your email address and password to continue.");
            return;
        }
        _submitting = true;
        AuthForm.IsEnabled = false;
        SubmitButton.Text = "Logging in…";
        try
        {
            var user = await _databaseService.LoginAsync(email, password);
            if (user != null)
            {
                UserSession.SignIn(user);

                if (_notificationRegistration != null)
                {
                    _ = _notificationRegistration.RegisterDeviceTokenAsync(user.Id);
                }

                _backgroundSync.RequestSync();
                await Shell.Current.GoToAsync("//MainPage");
            }
            else
                ShowError("That email and password don't match. Please try again.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            ShowError("Can't reach the server. Check your connection and try again.");
        }
        catch (Exception)
        {
            ShowError("There was an issue logging in, please try again.");
        }
        finally
        {
            _submitting = false;
            AuthForm.IsEnabled = true;
            SubmitButton.Text = "Log in";
        }
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }

    private void OnEmailCompleted(object sender, EventArgs e) => PasswordEntry.Focus();

    private void OnTogglePasswordClicked(object sender, EventArgs e)
    {
        PasswordEntry.IsPassword = !PasswordEntry.IsPassword;
        PasswordToggle.Text = PasswordEntry.IsPassword ? "Show" : "Hide";
    }

    private async void OnContinueAsGuestClicked(object sender, EventArgs e)
    {
        if (_submitting) return;
        await _databaseService.SignOutAsync();
        UserSession.SignOut();
        Helpers.ThemePreviewHelper.SelectTheme(Helpers.ThemePreviewHelper.Previews[0]);
        await Shell.Current.GoToAsync("//MainPage");
    }

    private async void OnGoToSignupClicked(object sender, EventArgs e)
    {
        if (_submitting) return;
        await Shell.Current.GoToAsync("SignupPage");
    }
}