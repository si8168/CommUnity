using CommUnity.Services;

namespace CommUnity.Views;

public partial class Home : ContentPage
{
    public Home()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        ConfigureDashboard();
    }

    private void ConfigureDashboard()
    {
        var user = UserSession.CurrentUser;
        string role = user?.Role ?? "Resident";
        bool isAdmin = UserSession.IsAdmin;

        // Update welcome message if username exists
        if (user is not null)
        {
            WelcomeLabel.Text = $"Welcome back, {user.Username}!";
        }

        // Toggle role-specific dashboard panels
        ResidentPanel.IsVisible = !isAdmin && role.Equals("Resident", StringComparison.OrdinalIgnoreCase);
        VolunteerPanel.IsVisible = !isAdmin && role.Equals("Volunteer", StringComparison.OrdinalIgnoreCase);
        AdminPanel.IsVisible = isAdmin || role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
    }

    private async void OnViewReportsClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("ReportsPage");

    private async void OnRequestCareClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("CreateCareRequestPage");

    private async void OnViewTasksClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("VolunteerTasksPage");

    private async void OnOpenAdminPanelClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("AdminPanel");
}