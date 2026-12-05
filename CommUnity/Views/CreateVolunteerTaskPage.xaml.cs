using CommUnity.Helpers;
using CommUnity.Services;
using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class CreateVolunteerTaskPage : ContentPage
{
    private readonly DatabaseService _database;
    private readonly SessionService _session;
    private bool _saving;

    public CreateVolunteerTaskPage(DatabaseService database, SessionService session)
    {
        InitializeComponent();
        _database = database;
        _session = session;
        TaskDatePicker.Date = DateTime.Today.AddDays(1);
        TaskTimePicker.Time = new TimeSpan(9, 0, 0);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LocationPicker.StartAsync();
    }

    private async void OnPublishClicked(object sender, EventArgs e)
    {
        if (_saving) return;
        if (string.IsNullOrWhiteSpace(_session.CurrentUserEmail))
        {
            await DisplayAlert("Sign in required", "Sign in before posting a volunteer task.", "OK");
            return;
        }
        if (string.IsNullOrWhiteSpace(TitleEntry.Text) ||
            string.IsNullOrWhiteSpace(DescriptionEditor.Text) ||
            string.IsNullOrWhiteSpace(LocationEntry.Text))
        {
            await DisplayAlert("Details required", "Enter a title, description, and meeting location.", "OK");
            return;
        }
        var localDateTime = TaskDatePicker.Date.Date.Add(TaskTimePicker.Time);
        if (localDateTime <= DateTime.Now)
        {
            await DisplayAlert("Invalid schedule", "Choose a future date and time.", "OK");
            return;
        }

        _saving = true;
        SaveTaskButton.IsEnabled = false;
        try
        {
            await _database.SaveVolunteerTaskAsync(new VolunteerTask
            {
                Title = TitleEntry.Text.Trim(),
                Description = DescriptionEditor.Text.Trim(),
                Location = LocationEntry.Text.Trim(),
                Latitude = LocationPicker.SelectedLatitude,
                Longitude = LocationPicker.SelectedLongitude,
                DateScheduled = localDateTime.ToUniversalTime(),
                Status = "Pending"
            });

            UnityPointsNotificationService.SetPendingPointsReason(
                UserSession.CurrentUser,
                "posting a volunteer task");

            if (UserSession.CurrentUser is not null)
            {
                try
                {
                    string actionKey = $"volunteer:{Guid.NewGuid():N}";
                    var reward = await _database.ApplyRewardAsync(actionKey, true, Guid.NewGuid());
                    UserSession.CurrentUser.PointsBalance = Math.Max(0, reward.PointsBalance);
                    UnityPointsNotificationService.SetBalanceForUser(
                        UserSession.CurrentUser,
                        UserSession.CurrentUser.PointsBalance);

                    int awardedDelta = reward.Delta > 0 ? reward.Delta : (reward.FirstAction ? 5 : 0);
                    if (awardedDelta > 0)
                    {
                        UnityPointsNotificationService.NotifyPointsAwarded(
                            UserSession.CurrentUser,
                            awardedDelta,
                            "posting a volunteer task",
                            "//VolunteerTasks");
                    }
                }
                catch (Exception rewardEx)
                {
                    System.Diagnostics.Debug.WriteLine($"[Volunteer task reward error]: {rewardEx.Message}");
                }
            }

            await DisplayAlert("Task published", "Volunteers can now find this task on the board.", "OK");
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception)
        {
            await DisplayAlert("Publish failed", "The task could not be saved. Please try again.", "OK");
        }
        finally
        {
            _saving = false;
            SaveTaskButton.IsEnabled = true;
        }
    }
}