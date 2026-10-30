using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class Signup : ContentPage
{
    private readonly DatabaseService _databaseService;

    public Signup(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    private async void OnRegisterClicked(object sender, EventArgs e)
    {
        var newUser = new User
        {
            Username = UsernameEntry.Text,
            Email = EmailEntry.Text,
            PasswordHash = PasswordEntry.Text, // Note: Hash in production
            Role = "Standard"
        };

        await _databaseService.SaveUserAsync(newUser);
        await DisplayAlert("Success", "Account created successfully!", "OK");
        await Shell.Current.GoToAsync("..");
    }
}