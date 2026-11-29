using System.Net;
using CommUnity.Services;

namespace CommUnity.Views;

public partial class AdminPanel : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly BackgroundDataSyncService _backgroundSync;
    private List<AdminUser> _users = new();
    private int? _selectedPointsUserId;
    private const int PageSize = 6;
    private int _pageIndex;
    private bool _busy;

    public AdminPanel(DatabaseService databaseService, BackgroundDataSyncService backgroundSync)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _backgroundSync = backgroundSync;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!UserSession.IsAdmin)
        {
            await Shell.Current.GoToAsync("//MainPage");
            return;
        }
        _backgroundSync.DataUpdated += OnBackgroundDataUpdated;
        await Task.WhenAll(LoadUsersAsync(true), LoadModerationAsync());
    }

    protected override void OnDisappearing()
    {
        _backgroundSync.DataUpdated -= OnBackgroundDataUpdated;
        base.OnDisappearing();
    }

    private void OnBackgroundDataUpdated(BackgroundDataKind kind)
    {
        if (kind != BackgroundDataKind.Admin) return;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Shell.Current?.CurrentPage != this || !UserSession.IsAdmin) return;
            await Task.WhenAll(LoadUsersAsync(true), LoadModerationAsync());
        });
    }

    private void SyncPointsTarget()
    {
        if (_selectedPointsUserId is int id)
        {
            var selected = _users.FirstOrDefault(user => user.Id == id);
            if (selected is not null)
            {
                SelectPointsTarget(selected);
                return;
            }

            _selectedPointsUserId = null;
            PointsTargetUserEntry.Text = string.Empty;
        }

        PointsSelectedUserLabel.IsVisible = false;
        PointsSelectedBalanceLabel.IsVisible = false;
        UpdatePointsSuggestions();
    }

    private void SelectPointsTarget(AdminUser user)
    {
        PointsTargetUserEntry.Text = user.Username;
        _selectedPointsUserId = user.Id;
        PointsSelectedUserLabel.Text = $"Selected: {user.Username}";
        PointsSelectedUserLabel.IsVisible = true;
        PointsSelectedBalanceLabel.Text = $"Current points: {user.PointsBalance}";
        PointsSelectedBalanceLabel.IsVisible = true;
        PointsSuggestions.IsVisible = false;
    }

    private void UpdatePointsSuggestions()
    {
        var query = PointsTargetUserEntry.Text?.Trim();
        if (string.IsNullOrEmpty(query) || _selectedPointsUserId is not null)
        {
            PointsSuggestions.IsVisible = false;
            return;
        }

        var matches = _users.Where(user =>
            user.Username.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        PointsSuggestions.ItemsSource = matches;
        PointsSuggestions.IsVisible = matches.Count > 0;
    }

    private void OnPointsTargetTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_selectedPointsUserId is int id &&
            _users.Any(user => user.Id == id && user.Username == e.NewTextValue))
            return;

        _selectedPointsUserId = null;
        PointsSelectedUserLabel.IsVisible = false;
        PointsSelectedBalanceLabel.IsVisible = false;
        UpdatePointsSuggestions();
    }

    private void OnPointsSuggestionClicked(object sender, EventArgs e)
    {
        if (_busy || sender is not Button { CommandParameter: AdminUser user }) return;
        var current = _users.FirstOrDefault(candidate => candidate.Id == user.Id);
        if (current is not null) SelectPointsTarget(current);
    }

    private async void OnApplyPointsClicked(object sender, EventArgs e)
    {
        if (_busy || sender is not Button { CommandParameter: AdminUser user }) return;
        var current = _users.FirstOrDefault(candidate => candidate.Id == user.Id);
        if (current is null) return;

        SelectPointsTarget(current);
        await AdminScrollView.ScrollToAsync(PointsSection, ScrollToPosition.Start, true);
        PointsAmountEntry.Focus();
    }

    private async Task LoadUsersAsync(bool forceRefresh = false)
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            _users = await _databaseService.GetAdminUsersAsync(forceRefresh);
            SyncPointsTarget();
            MemberCount.Text = _users.Count.ToString();
            ApplySearch();
            FeedbackLabel.IsVisible = _users.Count == 0;
            FeedbackLabel.Text = "No members here yet. The first profile will pop up here when it joins.";
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//MainPage");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            MemberCount.Text = "—";
            _users.Clear();
            SyncPointsTarget();
            UserList.ItemsSource = null;
            UserList.IsVisible = false;
            PaginationBar.IsVisible = false;
            ShowFeedback("The Pi API doesn't have the admin tools yet (404). Deploy the latest API, then hit Refresh.");
        }
        catch (Exception)
        {
            MemberCount.Text = "—";
            _users.Clear();
            SyncPointsTarget();
            UserList.ItemsSource = null;
            UserList.IsVisible = false;
            PaginationBar.IsVisible = false;
            ShowFeedback("The member list took a little detour. Please try Refresh.");
        }
        finally { SetBusy(false); }
    }

    private async void OnAddUserPointsClicked(object sender, EventArgs e) =>
        await AdjustSelectedUserPointsAsync(isAddition: true);

    private async void OnDeductUserPointsClicked(object sender, EventArgs e) =>
        await AdjustSelectedUserPointsAsync(isAddition: false);

    private async Task AdjustSelectedUserPointsAsync(bool isAddition)
    {
        if (_busy) return;

        var targetUser = _users.FirstOrDefault(user => user.Id == _selectedPointsUserId);
        if (targetUser is null)
        {
            await DisplayAlert("Select a User", "Choose a username from the suggestions first.", "OK");
            return;
        }

        if (!int.TryParse(PointsAmountEntry.Text?.Trim(), out int rawAmount) || rawAmount <= 0)
        {
            await DisplayAlert("Invalid Amount", "Enter a positive whole number of Unity Points.", "OK");
            return;
        }

        if (rawAmount > 100_000)
        {
            await DisplayAlert("Invalid Amount", "Enter at most 100,000 Unity Points.", "OK");
            return;
        }

        SetBusy(true);
        try
        {
            int signedDelta = isAddition ? rawAmount : -rawAmount;
            int updatedBalance = await _databaseService.AdjustAdminUserPointsAsync(
                targetUser.Id, signedDelta, targetUser.PointsBalance);
            int appliedDelta = updatedBalance - targetUser.PointsBalance;
            targetUser.PointsBalance = updatedBalance;
            SelectPointsTarget(targetUser);
            PointsAmountEntry.Text = string.Empty;
            ApplySearch();
            string actionSummary = appliedDelta switch
            {
                > 0 => $"Added +{appliedDelta} Unity Points to {targetUser.Username} (New balance: {updatedBalance} pts).",
                < 0 => $"Deducted {Math.Abs(appliedDelta)} Unity Points from {targetUser.Username} (New balance: {updatedBalance} pts).",
                _ => $"{targetUser.Username}'s balance remains {updatedBalance} Unity Points."
            };
            PointsFeedbackLabel.Text = actionSummary;
            PointsFeedbackLabel.IsVisible = true;
            await DisplayAlert("Unity Points Updated", actionSummary, "OK");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            try
            {
                _users = await _databaseService.GetAdminUsersAsync(true);
                SyncPointsTarget();
                ApplySearch();
                PointsFeedbackLabel.Text = "That member's balance changed. Review it and try again.";
            }
            catch (Exception refreshError) when (refreshError is HttpRequestException or TaskCanceledException)
            {
                PointsFeedbackLabel.Text = "That member's balance changed. Refresh the user list before trying again.";
            }
            PointsFeedbackLabel.IsVisible = true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//MainPage");
        }
        catch (Exception)
        {
            PointsFeedbackLabel.Text = "The points change didn't save. Please try again.";
            PointsFeedbackLabel.IsVisible = true;
        }
        finally { SetBusy(false); }
    }

    private void ApplySearch()
    {
        var query = UserSearch.Text?.Trim() ?? string.Empty;
        var matches = _users.Where(user =>
            user.Username.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            user.Email.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        var pageCount = Math.Max(1, (matches.Count + PageSize - 1) / PageSize);
        _pageIndex = Math.Clamp(_pageIndex, 0, pageCount - 1);
        var page = matches.Skip(_pageIndex * PageSize).Take(PageSize).ToList();
        UserList.ItemsSource = page;
        UserList.IsVisible = page.Count > 0;
        PaginationBar.IsVisible = pageCount > 1;
        PageLabel.Text = $"Page {_pageIndex + 1} of {pageCount}";
        PreviousPageButton.IsEnabled = _pageIndex > 0;
        NextPageButton.IsEnabled = _pageIndex < pageCount - 1;
        if (_users.Count > 0)
        {
            FeedbackLabel.Text = "No matches this time. Try a different name or email.";
            FeedbackLabel.IsVisible = matches.Count == 0;
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        LoadingIndicator.IsVisible = busy;
        LoadingIndicator.IsRunning = busy;
        UserList.IsEnabled = !busy;
        PaginationBar.IsEnabled = !busy;
        PointsTargetUserEntry.IsEnabled = !busy;
        PointsSuggestions.IsEnabled = !busy;
        PointsAmountEntry.IsEnabled = !busy;
        AddPointsButton.IsEnabled = !busy;
        DeductPointsButton.IsEnabled = !busy;
    }

    private void ShowFeedback(string message)
    {
        FeedbackLabel.Text = message;
        FeedbackLabel.IsVisible = true;
    }

    private async Task RunChangeAsync(Func<Task> change, string success, string? conflictMessage = null)
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            await change();
            _users = await _databaseService.GetAdminUsersAsync();
            SyncPointsTarget();
            MemberCount.Text = _users.Count.ToString();
            ApplySearch();
            ShowFeedback(success);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//MainPage");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Conflict && conflictMessage is not null)
        {
            ShowFeedback(conflictMessage);
        }
        catch (Exception)
        {
            ShowFeedback("That change didn't stick. Please give it another try.");
        }
        finally { SetBusy(false); }
    }

    private async Task LoadModerationAsync(bool forceRefresh = false)
    {
        var reportsTask = _databaseService.GetContentReportsAsync(forceRefresh);
        var historyTask = _databaseService.GetModerationHistoryAsync(forceRefresh);
        try
        {
            var reports = await reportsTask;
            ReportList.ItemsSource = reports;
            ReportList.IsVisible = reports.Count > 0;
            ReportFeedback.Text = reports.Count == 0 ? "All quiet here—no content reports yet." : string.Empty;
            ReportFeedback.IsVisible = reports.Count == 0;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            ReportFeedback.Text = "The report queue isn't on the Pi API yet (404). Deploy the latest API, then hit Refresh.";
            ReportFeedback.IsVisible = true;
        }
        catch (Exception)
        {
            ReportFeedback.Text = "The report queue took a little detour. Please try Refresh.";
            ReportFeedback.IsVisible = true;
        }

        try
        {
            var history = await historyTask;
            HistoryList.ItemsSource = history;
            HistoryList.IsVisible = history.Count > 0;
            HistoryFeedback.Text = history.Count == 0 ? "A clean slate—no moderation actions yet." : string.Empty;
            HistoryFeedback.IsVisible = history.Count == 0;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            HistoryFeedback.Text = "Moderation history isn't on the Pi API yet (404). Deploy the latest API, then hit Refresh.";
            HistoryFeedback.IsVisible = true;
        }
        catch (Exception)
        {
            HistoryFeedback.Text = "The history took a little detour. Please try Refresh.";
            HistoryFeedback.IsVisible = true;
        }
    }

    private async void OnRefreshClicked(object sender, EventArgs e)
    {
        await Task.WhenAll(LoadUsersAsync(true), LoadModerationAsync(true));
    }

    private void OnToggleReportsClicked(object sender, EventArgs e) => ToggleSection(ReportsBody, ToggleReportsButton);
    private void OnToggleHistoryClicked(object sender, EventArgs e) => ToggleSection(HistoryBody, ToggleHistoryButton);
    private void OnToggleUsersClicked(object sender, EventArgs e) => ToggleSection(UsersBody, ToggleUsersButton);

    private static void ToggleSection(VerticalStackLayout body, Button toggle)
    {
        body.IsVisible = !body.IsVisible;
        toggle.Text = body.IsVisible ? "Hide" : "Show";
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        _pageIndex = 0;
        ApplySearch();
    }

    private void OnPreviousPageClicked(object sender, EventArgs e)
    {
        if (_busy || _pageIndex == 0) return;
        _pageIndex--;
        ApplySearch();
    }

    private void OnNextPageClicked(object sender, EventArgs e)
    {
        if (_busy) return;
        _pageIndex++;
        ApplySearch();
    }

    private async void OnUsernameClicked(object sender, EventArgs e)
    {
        if (_busy || sender is not Button { CommandParameter: AdminUser user }) return;
        var answer = await DisplayPromptAsync("A new name for this member?",
            $"Choose a username for {user.Username} (up to 100 characters).",
            "Save name", "Never mind", "Username", maxLength: 100, initialValue: user.Username);
        if (answer is null) return;
        var username = answer.Trim();
        if (username.Length == 0)
        {
            await DisplayAlert("One little detail", "The username can't be empty.", "Got it");
            return;
        }
        if (username == user.Username) return;

        await RunChangeAsync(async () =>
        {
            await _databaseService.SetAdminUserUsernameAsync(user.Id, username);
            if (user.Id == UserSession.CurrentUser?.Id)
                UserSession.CurrentUser.Username = username;
        }, $"All set—{user.Username} is now {username}.", "That username is already taken. Try another one.");
        await LoadModerationAsync();
    }

    private async void OnRoleClicked(object sender, EventArgs e)
    {
        if (_busy || sender is not Button { CommandParameter: AdminUser user }) return;
        if (user.Id == UserSession.CurrentUser?.Id)
        {
            await DisplayAlert("No self-serve role swaps", "Ask another admin to change your role for you.", "Got it");
            return;
        }
        var role = await DisplayActionSheet($"Pick a role for {user.Username}", "Never mind", null, "Standard", "Admin");
        if (role is not ("Standard" or "Admin") || role == user.Role) return;
        if (!await DisplayAlert("Ready to switch roles?", $"Give {user.Username} the {role} role? They'll be signed out of their current sessions.", "Change role", "Keep as is")) return;
        await RunChangeAsync(() => _databaseService.SetAdminUserRoleAsync(user.Id, role), $"All set—{user.Username} now has the {role} role.");
        await LoadModerationAsync();
    }

    private async void OnStatusClicked(object sender, EventArgs e)
    {
        if (_busy || sender is not Button { CommandParameter: AdminUser user }) return;
        if (user.Id == UserSession.CurrentUser?.Id)
        {
            await DisplayAlert("Not your own account", "Ask another admin if your account needs a status change.", "Got it");
            return;
        }
        var action = user.IsDisabled ? "Enable" : "Disable";
        var detail = user.IsDisabled ? "They'll be able to sign in again." : "They'll be signed out and won't be able to sign in.";
        if (!await DisplayAlert($"{action} {user.Username}'s account?", detail, action, "Keep as is")) return;
        await RunChangeAsync(() => _databaseService.SetAdminUserDisabledAsync(user.Id, !user.IsDisabled), $"All set—{user.Username}'s account is now {(user.IsDisabled ? "active" : "disabled")}.");
        await LoadModerationAsync();
    }

    private async void OnDeleteClicked(object sender, EventArgs e)
    {
        if (_busy || sender is not Button { CommandParameter: AdminUser user } || !user.IsDisabled) return;
        if (user.Id == UserSession.CurrentUser?.Id)
        {
            await DisplayAlert("Not your own account", "Another admin would need to handle your account.", "Got it");
            return;
        }
        var confirmed = await DisplayAlert("Delete this account for good?",
            $"Permanently delete {user.Username}'s disabled account? They won't be able to sign in. Existing posts and moderation history will stay.",
            "Delete account", "Keep account");
        if (!confirmed) return;
        await RunChangeAsync(() => _databaseService.DeleteAdminUserAsync(user.Id),
            $"{user.Username}'s account was deleted.");
        await LoadModerationAsync();
    }

    private async void OnPasswordClicked(object sender, EventArgs e)
    {
        if (_busy || sender is not Button { CommandParameter: AdminUser user }) return;
        if (user.Id == UserSession.CurrentUser?.Id)
        {
            await DisplayAlert("A little help needed", "Ask another admin to reset your password for you.", "Got it");
            return;
        }
        if (!await DisplayAlert("Fresh password coming up", $"Generate a temporary password for {user.Username}? They'll be signed out of their current sessions.", "Reset password", "Keep as is")) return;
        if (_busy) return;
        SetBusy(true);
        try
        {
            var password = await _databaseService.ResetAdminUserPasswordAsync(user.Id);
            await DisplayAlert("One-time password reveal", $"{user.Username}: {password}\n\nPlease share it securely. This is the only time you'll see it.", "I've got it");
            ShowFeedback($"All set—{user.Username}'s password was reset.");
            await LoadModerationAsync();
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//MainPage");
        }
        catch (Exception)
        {
            ShowFeedback("That password reset didn't go through. Please try again.");
        }
        finally { SetBusy(false); }
    }

    private async void OnResolveClicked(object sender, EventArgs e) => await ReviewAsync(sender, "Resolved");
    private async void OnDismissClicked(object sender, EventArgs e) => await ReviewAsync(sender, "Dismissed");

    private async Task ReviewAsync(object sender, string status)
    {
        if (_busy || sender is not Button { CommandParameter: ContentReportItem report } || !report.IsOpen) return;
        var note = await DisplayPromptAsync($"{status} report", "What led to this decision? Add a short note for the team. This won't hide or remove the content.", "Continue", "Never mind", "Decision note", maxLength: 1000);
        if (note is null) return;
        if (string.IsNullOrWhiteSpace(note))
        {
            await DisplayAlert("One quick note first", "Please add a reason so the team knows what happened.", "Got it");
            return;
        }
        if (!await DisplayAlert($"{status} report?", $"Mark report #{report.Id} as {status.ToLowerInvariant()}? This won't hide or remove the content.", status, "Keep open")) return;
        SetBusy(true);
        try
        {
            await _databaseService.ReviewContentReportAsync(report.Id, status, note);
            await LoadModerationAsync();
        }
        catch (Exception)
        {
            ReportFeedback.Text = "That decision didn't save. Please Refresh and try again.";
            ReportFeedback.IsVisible = true;
        }
        finally { SetBusy(false); }
    }
}
