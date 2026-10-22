namespace CommUnity.Views;

public partial class ProfilePage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public ProfilePage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var users = await _databaseService.GetUsersAsync();
        // Display user info profile details here
    }
}