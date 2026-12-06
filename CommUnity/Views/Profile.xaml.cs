using CommUnity.Shared.Models;
using CommUnity.ViewModels;
using System.Text.Json;

namespace CommUnity.Views;

public partial class ProfilePage : ContentPage
{
    private static readonly string[] AvatarPalette =
    [
        "#2563EB", // Royal Blue
        "#7C3AED", // Violet
        "#059669", // Emerald
        "#D97706", // Amber
        "#DB2777", // Rose
        "#0891B2"  // Cyan
    ];

    private readonly DatabaseService _databaseService;
    private List<ProfileActivityItem> _allActivity = [];
    private List<ProfileActivityItem> _myReportItems = [];
    private bool _showingAllReportsOnly;
    private int _badgeLoadVersion;

    public ProfilePage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        BindUserProfile();
        await Task.WhenAll(LoadCommunityStatsAndActivityAsync(), LoadBadgesAsync());
    }

    private async Task LoadBadgesAsync()
    {
        if (UserSession.CurrentUser is null)
            return;

        var sessionGeneration = UserSession.Generation;
        var loadVersion = ++_badgeLoadVersion;
        BindableLayout.SetItemsSource(BadgesList, null);
        BadgeStatusLabel.Text = "Loading badge progress...";
        BadgeStatusLabel.IsVisible = true;

        try
        {
            var counts = await _databaseService.GetProfileBadgeCountsAsync();
            if (sessionGeneration != UserSession.Generation || loadVersion != _badgeLoadVersion)
                return;

            ProfileBadge[] badges =
            [
                ProfileBadge.FromCount("Messages Sent", "messages", counts.MessagesSent, [1, 100]),
                ProfileBadge.FromCount("Reports Submitted", "reports", counts.ReportsSubmitted, [1, 10, 25, 50]),
                ProfileBadge.FromCount("Care Requests Posted", "care", counts.CareRequestsPosted, [1, 3, 10, 25]),
                ProfileBadge.FromCount("Volunteer Tasks Posted", "volunteer", counts.VolunteerTasksPosted, [1, 5, 20, 50]),
                ProfileBadge.FromCount("Community Voter", "voting", counts.ReportsVotedOn, [1, 10, 25, 100])
            ];

            BindableLayout.SetItemsSource(BadgesList, badges);
            BadgeStatusLabel.IsVisible = false;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            if (sessionGeneration == UserSession.Generation && loadVersion == _badgeLoadVersion)
                BadgeStatusLabel.Text = "Badge progress is unavailable right now.";
        }
    }

    private void BindUserProfile()
    {
        var user = UserSession.CurrentUser;
        if (user is null)
        {
            GuestBannerCard.IsVisible = true;
            SignedInContainer.IsVisible = false;
            return;
        }

        GuestBannerCard.IsVisible = false;
        SignedInContainer.IsVisible = true;

        var name = string.IsNullOrWhiteSpace(user.Username) ? user.Email.Split('@')[0] : user.Username;
        HeaderUsernameLabel.Text = name;
        HeaderEmailLabel.Text = user.Email;
        AvatarInitialsLabel.Text = BuildInitials(name);
        ApplySavedAvatarColor(user.Email);

        RoleBadgeLabel.Text = UserSession.RoleDisplayName;
        MemberSinceLabel.Text = $"Joined {user.DateCreated.ToLocalTime():MMM yyyy}";

        UsernameEntry.Text = user.Username;
        EmailEntry.Text = user.Email;
        CurrentPasswordEntry.Text = string.Empty;
        NewPasswordEntry.Text = string.Empty;

        if (UserSession.IsAdmin)
        {
            RolePermissionsLabel.Text =
                "Full Administrator access: manage users, assign roles, moderate content, and manage community reports & tasks.";
            RoleActionButton.IsVisible = true;
            RoleActionButton.Text = "Open Admin Panel";
        }
        else if (UserSession.IsVolunteerOrOrganizer)
        {
            RolePermissionsLabel.Text =
                "Organizer / Volunteer access: create, claim, and complete community volunteer tasks in addition to all standard resident features.";
            RoleActionButton.IsVisible = false;
        }
        else
        {
            RolePermissionsLabel.Text =
                "Standard Resident access: submit neighborhood reports, vote on issues, request care assistance, message neighbors, and view volunteer boards.";
            RoleActionButton.IsVisible = true;
            RoleActionButton.Text = "Request Volunteer / Organizer Role";
        }
    }

    private async Task LoadCommunityStatsAndActivityAsync()
    {
        var user = UserSession.CurrentUser;
        if (user is null)
            return;

        try
        {
            var reportsTask = _databaseService.GetReportsAsync(true);
            var careTask = _databaseService.GetCareRequestsAsync(true);
            var tasksTask = _databaseService.GetVolunteerTasksAsync(true);
            await Task.WhenAll(reportsTask, careTask, tasksTask);

            var myReports = (await reportsTask)
                .Where(r => r.UserId == user.Id)
                .OrderByDescending(r => r.DateCreated)
                .ToList();

            var myCareRequests = (await careTask)
                .Where(c => c.RequesterEmail.Equals(user.Email, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var myTasks = (await tasksTask)
                .Where(t => t.AssignedVolunteerEmail.Equals(user.Email, StringComparison.OrdinalIgnoreCase))
                .ToList();

            ReportsCountLabel.Text = myReports.Count.ToString();
            CareRequestsCountLabel.Text = myCareRequests.Count.ToString();
            TasksCountLabel.Text = myTasks.Count.ToString();

            _myReportItems = myReports.Select(r => new ProfileActivityItem(
                "Report",
                r.Id,
                r.Title,
                $"{r.Category} · {r.DateCreated.ToLocalTime():dd MMM yyyy}",
                r.Status,
                $"{r.Status} ›",
                r.DateCreated)).ToList();

            var activity = new List<ProfileActivityItem>();
            activity.AddRange(_myReportItems);

            activity.AddRange(myCareRequests.Select(c => new ProfileActivityItem(
                "CareRequest",
                c.Id,
                c.Title,
                $"Care Request · {c.Category} · {c.DateCreated.ToLocalTime():dd MMM}",
                c.Status,
                $"{c.Status} ›",
                c.DateCreated)));

            activity.AddRange(myTasks.Select(t => new ProfileActivityItem(
                "VolunteerTask",
                t.Id,
                t.Title,
                "Volunteer Task",
                t.Status,
                $"{t.Status} ›",
                DateTime.UtcNow)));

            _allActivity = activity
                .OrderByDescending(a => a.Timestamp)
                .ToList();

            RenderActivityList();
        }
        catch
        {
            // Keep cached/default zeros if offline
        }
    }

    private void RenderActivityList()
    {
        if (_showingAllReportsOnly)
        {
            ActivitySectionTitleLabel.Text = $"My Posted Reports ({_myReportItems.Count})";
            ToggleActivityViewButton.Text = "Recent All";
            EmptyActivityLabel.Text = "You haven't submitted any reports yet.";
            EmptyActivityLabel.IsVisible = _myReportItems.Count == 0;
            RecentActivityCollectionView.ItemsSource = _myReportItems;
        }
        else
        {
            ActivitySectionTitleLabel.Text = "My Recent Activity";
            ToggleActivityViewButton.Text = $"My Reports ({_myReportItems.Count})";
            EmptyActivityLabel.Text = "No reports, care requests, or volunteer tasks yet.";
            var recent = _allActivity.Take(3).ToList();
            EmptyActivityLabel.IsVisible = recent.Count == 0;
            RecentActivityCollectionView.ItemsSource = recent;
        }
    }

    private void OnReportsStatTapped(object sender, TappedEventArgs e)
    {
        _showingAllReportsOnly = true;
        RenderActivityList();
    }

    private void OnToggleActivityViewClicked(object sender, EventArgs e)
    {
        _showingAllReportsOnly = !_showingAllReportsOnly;
        RenderActivityList();
    }

    private void OnAvatarTapped(object sender, TappedEventArgs e)
    {
        var email = UserSession.CurrentUser?.Email;
        if (string.IsNullOrWhiteSpace(email))
            return;

        var key = $"avatar_color_idx_{email.ToLowerInvariant()}";
        var nextIndex = (Preferences.Default.Get(key, 0) + 1) % AvatarPalette.Length;
        Preferences.Default.Set(key, nextIndex);
        AvatarBorder.BackgroundColor = Color.FromArgb(AvatarPalette[nextIndex]);
    }

    private void ApplySavedAvatarColor(string email)
    {
        var key = $"avatar_color_idx_{email.ToLowerInvariant()}";
        var idx = Preferences.Default.Get(key, 0) % AvatarPalette.Length;
        AvatarBorder.BackgroundColor = Color.FromArgb(AvatarPalette[idx]);
    }

    private async void OnRoleActionClicked(object sender, EventArgs e)
    {
        var user = UserSession.CurrentUser;
        if (user is null)
            return;

        if (UserSession.IsAdmin)
        {
            await Shell.Current.GoToAsync("//AdminPanel");
            return;
        }

        var choice = await DisplayActionSheet(
            "Select the role you would like to request",
            "Cancel",
            null,
            "Volunteer",
            "Community Organizer");

        if (string.IsNullOrWhiteSpace(choice) || choice == "Cancel")
            return;

        try
        {
            await _databaseService.SubmitContentReportAsync(
                "User",
                user.Id,
                $"{choice} Role Request",
                $"User {user.Username} ({user.Email}) requested an upgrade from {user.Role} to {choice}.");

            await DisplayAlert(
                "Request sent",
                $"Your request to become a {choice} has been sent to the Admin team for review.",
                "OK");
        }
        catch (Exception)
        {
            await DisplayAlert("Request failed", "Could not submit your role request right now. Please try again.", "OK");
        }
    }

    private async void OnActivityItemTapped(object sender, TappedEventArgs e)
    {
        if (e.Parameter is not ProfileActivityItem item)
            return;

        if (item.Kind == "Report" && item.Id > 0)
            await Shell.Current.GoToAsync($"{nameof(ReportDetailsPage)}?ReportId={item.Id}");
        else if (item.Kind == "CareRequest")
            await Shell.Current.GoToAsync("//CareRequests");
        else if (item.Kind == "VolunteerTask")
            await Shell.Current.GoToAsync("//VolunteerTasks");
    }

    private async void OnSaveProfileClicked(object sender, EventArgs e)
    {
        if (UserSession.CurrentUser is null)
            return;

        var newUsername = UsernameEntry.Text?.Trim() ?? string.Empty;
        var currentPwd = CurrentPasswordEntry.Text ?? string.Empty;
        var newPwd = NewPasswordEntry.Text ?? string.Empty;

        if (string.IsNullOrWhiteSpace(newUsername))
        {
            await DisplayAlert("Name required", "Display name cannot be empty.", "OK");
            return;
        }

        if (!string.IsNullOrWhiteSpace(newPwd) && string.IsNullOrWhiteSpace(currentPwd))
        {
            await DisplayAlert("Current password required", "Enter your current password to set a new password.", "OK");
            return;
        }

        SaveProfileButton.IsEnabled = false;
        try
        {
            var updated = await _databaseService.UpdateProfileAsync(
                newUsername,
                string.IsNullOrWhiteSpace(currentPwd) ? null : currentPwd,
                string.IsNullOrWhiteSpace(newPwd) ? null : newPwd);

            if (updated is not null)
            {
                UserSession.UpdateCurrentUser(updated);
                BindUserProfile();
            }

            await DisplayAlert("Profile updated", "Your profile changes have been saved.", "OK");
        }
        catch (InvalidOperationException ex)
        {
            await DisplayAlert("Update failed", ex.Message, "OK");
        }
        catch (Exception)
        {
            await DisplayAlert("Connection error", "Could not reach the server to save your profile.", "OK");
        }
        finally
        {
            SaveProfileButton.IsEnabled = true;
        }
    }

    private async void OnSignInClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//LoginPage");

    private async void OnSignOutClicked(object sender, EventArgs e)
    {
        await _databaseService.SignOutAsync();
        UserSession.SignOut();
        SettingsPage.ApplyThemeForCurrentUser();
        await Shell.Current.GoToAsync("//LoginPage");
    }

    private static string BuildInitials(string name)
    {
        var parts = name.Split([' ', '.', '_', '-'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
        return name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "?";
    }
}

public sealed record ProfileActivityItem(
    string Kind,
    int Id,
    string Title,
    string Subtitle,
    string Status,
    string StatusDisplay,
    DateTime Timestamp);