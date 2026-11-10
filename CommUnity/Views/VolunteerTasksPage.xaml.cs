using CommUnity.Services;

namespace CommUnity.Views;

public partial class VolunteerTasksPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly SessionService _session;
    private List<VolunteerTask> _tasks = new();

    public VolunteerTasksPage(DatabaseService databaseService, SessionService session)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _session = session;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RefreshTasksAsync();
    }

    private async Task RefreshTasksAsync(bool forceRefresh = false)
    {
        try
        {
            _tasks = await _databaseService.GetVolunteerTasksAsync(forceRefresh);
            ApplyFilter();
        }
        catch (Exception)
        {
            await DisplayAlert("Tasks unavailable", "Could not load volunteer tasks from local storage.", "OK");
        }
    }

    private void ApplyFilter()
    {
        if (VolunteerTasksCollectionView is null || TaskFilterPicker is null || TaskSearchBar is null) return;
        var filter = TaskFilterPicker.SelectedItem?.ToString();
        var query = TaskSearchBar.Text?.Trim() ?? string.Empty;
        var email = _session.CurrentUserEmail;
        VolunteerTasksCollectionView.ItemsSource = _tasks
            .Where(t => string.IsNullOrWhiteSpace(query) ||
                t.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                t.Location.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Where(t => filter switch
            {
                "Available" => t.Status == "Pending" && string.IsNullOrWhiteSpace(t.AssignedVolunteerEmail),
                "My Tasks" => !string.IsNullOrWhiteSpace(email) &&
                    string.Equals(t.AssignedVolunteerEmail, email, StringComparison.OrdinalIgnoreCase),
                "Completed" => t.Status == "Completed",
                _ => true
            })
            .OrderBy(t => t.Status == "Completed")
            .ThenBy(t => t.DateScheduled)
            .ToList();
    }

    private void OnFilterChanged(object sender, EventArgs e) => ApplyFilter();
    private void OnSearchChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
    private async void OnRefreshClicked(object sender, EventArgs e) => await RefreshTasksAsync(true);

    private async void OnCreateTaskClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_session.CurrentUserEmail))
        {
            await DisplayAlert("Sign in required", "Sign in before posting a community service task.", "OK");
            await Shell.Current.GoToAsync(nameof(LoginPage));
            return;
        }

        await Shell.Current.GoToAsync(nameof(CreateVolunteerTaskPage));
    }

    private async void OnViewDetailsClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: int taskId })
            await Shell.Current.GoToAsync(nameof(TaskDetailsPage),
                new Dictionary<string, object> { ["TaskId"] = taskId });
    }
}
