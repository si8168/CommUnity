using CommUnity.Services;
using Plugin.Firebase.CloudMessaging;

namespace CommUnity.Views;

public partial class Home : ContentPage
{
    public Home()
    {
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            ConfigureDashboard();
            await FetchAndPrintFcmTokenAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Home OnAppearing error]: {ex}");
        }
    }

    private void ConfigureDashboard()
    {
        var user = UserSession.CurrentUser;
        string role = user?.Role ?? "Resident";
        bool isAdmin = UserSession.IsAdmin;

        if (user is not null)
        {
            WelcomeLabel.Text = $"Welcome back, {user.Username}!";
        }
        else
        {
            WelcomeLabel.Text = "Welcome to CommUnity";
        }

        ResidentPanel.IsVisible = !isAdmin && role.Equals("Resident", StringComparison.OrdinalIgnoreCase);
        VolunteerPanel.IsVisible = !isAdmin && role.Equals("Volunteer", StringComparison.OrdinalIgnoreCase);
        AdminPanel.IsVisible = isAdmin || role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
    }

    private async Task FetchAndPrintFcmTokenAsync()
    {
        try
        {
            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
            var token = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();
            System.Diagnostics.Debug.WriteLine($"FCM_TOKEN_DEBUG: {token}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error getting FCM token: {ex.Message}");
        }
    }

    private async void OnViewReportsClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("ReportsPage");

    private async void OnRequestCareClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("CreateCareRequestPage");

    private async void OnViewTasksClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("VolunteerTasksPage");

    private async void OnOpenAdminPanelClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//AdminPanel");
}