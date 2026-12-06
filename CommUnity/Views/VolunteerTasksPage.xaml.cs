using CommUnity.Services;

namespace CommUnity.Views;

public partial class VolunteerTasksPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly BackgroundDataSyncService _backgroundSync;
    private readonly SessionService _session;
    private List<VolunteerTask> _tasks = new();

    public VolunteerTasksPage(DatabaseService databaseService, SessionService session,
        BackgroundDataSyncService backgroundSync)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _session = session;
        _backgroundSync = backgroundSync;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _backgroundSync.DataUpdated += OnBackgroundDataUpdated;
        await RefreshTasksAsync();
    }

    protected override void OnDisappearing()
    {
        _backgroundSync.DataUpdated -= OnBackgroundDataUpdated;
        base.OnDisappearing();
    }

    private void OnBackgroundDataUpdated(BackgroundDataKind kind)
    {
        if (kind != BackgroundDataKind.VolunteerTasks) return;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Shell.Current?.CurrentPage == this)
                await RefreshTasksAsync();
        });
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
        var visibleTasks = _tasks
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
        VolunteerTasksCollectionView.ItemsSource = visibleTasks;
        ResultsLabel.Text = $"{visibleTasks.Count} task{(visibleTasks.Count == 1 ? "" : "s")} to explore";
    }

    private void OnFilterChanged(object sender, EventArgs e) => ApplyFilter();
    private void OnSearchChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
    private async void OnRefreshClicked(object sender, EventArgs e) => await RefreshTasksAsync(true);

    private async void OnCreateTaskClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_session.CurrentUserEmail))
        {
            await DisplayAlert("Sign in required", "Sign in before posting a community service task.", "OK");
            await Shell.Current.GoToAsync("//LoginPage");
            return;
        }

        if (!UserSession.IsVolunteerOrOrganizer)
        {
            await DisplayAlert(
                "Access restricted",
                "Only Community Organizers and Volunteers can create volunteer tasks. You can request this role from your Profile page.",
                "OK");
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
