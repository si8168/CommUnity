using System.Globalization;
using CommUnity.Helpers;
using CommUnity.Services;

namespace CommUnity.Views;

public partial class TaskDetailsPage : ContentPage, IQueryAttributable
{
    private readonly DatabaseService _databaseService;
    private readonly SessionService _session;
    private int _taskId;
    private VolunteerTask? _task;

    public TaskDetailsPage(DatabaseService databaseService, SessionService session)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _session = session;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("TaskId", out var value) &&
            int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out var id))
        {
            _taskId = id;
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadTaskAsync();
    }

    private async Task LoadTaskAsync()
    {
        TaskTitleLabel.Text = "Loading task...";
        TaskContent.IsVisible = false;
        TaskStatusBadge.IsVisible = false;
        TaskStateLabel.IsVisible = false;
        DeleteTaskButton.IsVisible = false;

        if (_taskId <= 0)
        {
            TaskTitleLabel.Text = "No task selected";
            TaskStateLabel.Text = "Choose an opportunity on the volunteer task board.";
            TaskStateLabel.IsVisible = true;
            return;
        }

        _task = await _databaseService.GetVolunteerTaskAsync(_taskId);
        if (_task is null)
        {
            TaskTitleLabel.Text = "Task not found";
            TaskStateLabel.Text = "This task is no longer available.";
            TaskStateLabel.IsVisible = true;
            return;
        }

        TaskTitleLabel.Text = _task.Title;
        TaskDescriptionLabel.Text = string.IsNullOrWhiteSpace(_task.Description)
            ? "No description provided." : _task.Description;
        TaskLocationLabel.Text = string.IsNullOrWhiteSpace(_task.Location) ? "Not specified" : _task.Location;
        OpenMapButton.IsVisible = _task.Latitude.HasValue && _task.Longitude.HasValue;
        TaskDateLabel.Text = _task.DateScheduled.ToLocalTime().ToString("dd MMM yyyy, h:mm tt");
        TaskStatusLabel.Text = _task.Status;
        TaskStatusBadge.IsVisible = true;
        TaskContent.IsVisible = true;
        DeleteTaskButton.IsVisible = UserSession.IsAdmin ||
            (!string.IsNullOrWhiteSpace(_session.CurrentUserEmail) &&
             string.Equals(_task.CreatorEmail, _session.CurrentUserEmail, StringComparison.OrdinalIgnoreCase));

        var available = _task.Status.Equals("Pending", StringComparison.OrdinalIgnoreCase) &&
                        string.IsNullOrWhiteSpace(_task.AssignedVolunteerEmail);
        var signedIn = !string.IsNullOrWhiteSpace(_session.CurrentUserEmail);
        ClaimTaskButton.IsVisible = available && signedIn;
        ClaimTaskButton.IsEnabled = available && signedIn;
        SignInButton.IsVisible = available && !signedIn;
        CompleteTaskButton.IsVisible = signedIn &&
            string.Equals(_task.AssignedVolunteerEmail, _session.CurrentUserEmail, StringComparison.OrdinalIgnoreCase) &&
            _task.Status == "In Progress";

        ClaimInfoLabel.Text = available
            ? (signedIn ? "Claiming will assign this task to your signed-in account."
                        : "Sign in before claiming this opportunity.")
            : (_task.Status.Equals("Completed", StringComparison.OrdinalIgnoreCase)
               ? "This task has already been completed."
               : _task.AssignedVolunteerEmail == _session.CurrentUserEmail && signedIn
               ? "You are assigned to this task."
               : "This task is no longer available to claim.");
    }

    private async void OnClaimTaskClicked(object sender, EventArgs e)
    {
        if (_task is null || string.IsNullOrWhiteSpace(_session.CurrentUserEmail))
        {
            await DisplayAlert("Sign in required", "Please sign in before claiming a volunteer task.", "OK");
            return;
        }

        ClaimTaskButton.IsEnabled = false;
        try
        {
            var claimed = await _databaseService.TryClaimVolunteerTaskAsync(_task.Id, _session.CurrentUserEmail);
            await LoadTaskAsync();
            if (claimed)
            {
                await DisplayAlert("Task claimed", "This opportunity has been assigned to you.", "OK");
                await Shell.Current.GoToAsync("..");
            }
            else
            {
                await DisplayAlert("Unavailable", "Someone has already claimed this task, or its status changed.", "OK");
            }
        }
        catch (Exception)
        {
            await DisplayAlert("Claim failed", "We couldn't save the claim. Please try again.", "OK");
            await LoadTaskAsync();
        }
    }

    private async void OnCompleteTaskClicked(object sender, EventArgs e)
    {
        if (_task is null || string.IsNullOrWhiteSpace(_session.CurrentUserEmail)) return;
        CompleteTaskButton.IsEnabled = false;
        try
        {
            int awardedDelta = 0;
            var completed = await _databaseService.TryCompleteVolunteerTaskAsync(_task.Id, _session.CurrentUserEmail);
            if (completed)
            {
                if (UserSession.CurrentUser is not null)
                {
                    try
                    {
                        var reward = await _databaseService.ApplyRewardAsync(
                            $"task-complete:{_task.Id}",
                            true,
                            Guid.NewGuid());
                        UserSession.CurrentUser.PointsBalance = Math.Max(0, reward.PointsBalance);
                        UnityPointsNotificationService.SetBalanceForUser(
                            UserSession.CurrentUser,
                            UserSession.CurrentUser.PointsBalance);
                        awardedDelta = reward.Delta;
                        UnityPointsNotificationService.NotifyPointsAwarded(
                            UserSession.CurrentUser, reward.Delta,
                            "completing a volunteer task", "//VolunteerTasks");
                    }
                    catch (Exception rewardEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Volunteer task reward error]: {rewardEx.Message}");
                    }
                }
            }

            await LoadTaskAsync();
            await DisplayAlert(completed ? "Task completed" : "Task unchanged",
                completed ? "Thank you! Your task is now marked completed." :
                    "Only the assigned volunteer can complete an in-progress task.", "OK");
            (Shell.Current as AppShell)?.ShowPointsBanner(awardedDelta, "from completing a volunteer task");
        }
        catch (Exception)
        {
            await DisplayAlert("Unable to complete task", "Could not save the change.", "OK");
        }
        finally
        {
            CompleteTaskButton.IsEnabled = true;
        }
    }

    private async void OnSignInClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//LoginPage");

    private async void OnDeleteTaskClicked(object sender, EventArgs e)
    {
        if (_task is null || !DeleteTaskButton.IsVisible) return;
        if (!await DisplayAlert("Delete task?", "Permanently delete this volunteer task?",
                "Delete", "Cancel")) return;

        DeleteTaskButton.IsEnabled = false;
        try
        {
            await _databaseService.DeleteVolunteerTaskAsync(_task.Id);
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception)
        {
            await DisplayAlert("Task not deleted", "Could not delete this task. Please try again.", "OK");
            DeleteTaskButton.IsEnabled = true;
        }
    }

    private async void OnOpenMapClicked(object sender, EventArgs e)
    {
        if (_task?.Latitude is not double latitude || _task.Longitude is not double longitude) return;
        var lat = latitude.ToString("R", CultureInfo.InvariantCulture);
        var lon = longitude.ToString("R", CultureInfo.InvariantCulture);
        try
        {
            await Launcher.Default.OpenAsync(new Uri(
                $"https://www.openstreetmap.org/?mlat={lat}&mlon={lon}#map=17/{lat}/{lon}"));
        }
        catch (Exception)
        {
            await DisplayAlert("Map unavailable", "Could not open the meeting point on this device.", "OK");
        }
    }
}
