namespace CommUnity.Views;

public partial class LoginPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly CommUnity.Services.SessionService _session;

    public LoginPage(DatabaseService databaseService, CommUnity.Services.SessionService session)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _session = session;
    }

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        var email = EmailEntry.Text;
        var password = PasswordEntry.Text;

        var user = await _databaseService.GetUserByEmailAsync(email);
        if (user != null && user.PasswordHash == password) // Note: Hash in production
        {
            _session.CurrentUserEmail = user.Email;
            await DisplayAlert("Success", "Welcome back!", "OK");
            // Navigate to main shell/home
            await Shell.Current.GoToAsync("//MainPage");
        }
        else
        {
            await DisplayAlert("Error", "Invalid email or password", "OK");
        }
    }

    private async void OnGoToSignupClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(Signup));
    }
}
