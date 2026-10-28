namespace CommUnity.Controls;

public partial class NavigationMenu : ContentView
{
    public event EventHandler<string>? DestinationSelected;

    public NavigationMenu()
    {
        InitializeComponent();
    }

    private void OnProfileClicked(object sender, EventArgs e) => Select("Profile");
    private void OnNotificationsClicked(object sender, EventArgs e) => Select("Notifications");
    private void OnCareRequestsClicked(object sender, EventArgs e) => Select("CareRequests");
    private void OnVolunteerTasksClicked(object sender, EventArgs e) => Select("VolunteerTasks");
    private void OnAboutClicked(object sender, EventArgs e) => Select("About");
    private void OnSettingsClicked(object sender, EventArgs e) => Select("Settings");

    private void Select(string route) => DestinationSelected?.Invoke(this, route);
}
