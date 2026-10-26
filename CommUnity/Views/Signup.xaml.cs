namespace CommUnity.Views;

public partial class Signup : ContentPage
{
    private readonly DatabaseService _databaseService;
    private bool _submitting;

    public Signup(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    private void OnUsernameCompleted(object sender, EventArgs e) => EmailEntry.Focus();
    private void OnEmailCompleted(object sender, EventArgs e) => PasswordEntry.Focus();

    private void OnTogglePasswordClicked(object sender, EventArgs e)
    {
        PasswordEntry.IsPassword = !PasswordEntry.IsPassword;
        PasswordToggle.Text = PasswordEntry.IsPassword ? "Show" : "Hide";
        SemanticProperties.SetDescription(PasswordToggle, PasswordEntry.IsPassword ? "Show password" : "Hide password");
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
        SemanticScreenReader.Announce(message);
    }

    private async void OnRegisterClicked(object sender, EventArgs e)
    {
        if (_submitting) return;
        ErrorLabel.IsVisible = false;
        var username = UsernameEntry.Text?.Trim() ?? string.Empty;
        var email = EmailEntry.Text?.Trim() ?? string.Empty;
        var password = PasswordEntry.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            ShowError("Choose a username and password to get started.");
            return;
        }
        if (!System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email)
        {
            ShowError("Enter a valid email address.");
            return;
        }
        _submitting = true;
        AuthForm.IsEnabled = false;
        SubmitButton.Text = "Creating your account…";
        try
        {
            if (await _databaseService.GetUserByEmailAsync(email) != null)
            {
                ShowError("There's already an account with that email. Try logging in.");
                return;
            }
            await _databaseService.SaveUserAsync(new User
            {
                Username = username,
                Email = email,
                PasswordHash = password, // Uses the existing local authentication format.
                Role = "Standard"
            });
            PasswordEntry.Text = string.Empty;
            await DisplayAlert("Welcome", "Your account is ready. Log in to get started.", "Continue");
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception)
        {
            ShowError("There was a issue with creating your account. Please try again.");
        }
        finally
        {
            _submitting = false;
            AuthForm.IsEnabled = true;
            SubmitButton.Text = "Create my account";
        }
    }

    private async void OnGoToLoginClicked(object sender, EventArgs e)
    {
        if (_submitting) return;
        await Shell.Current.GoToAsync("..");
    }
}
