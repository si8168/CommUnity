using System.Globalization;
using CommUnity.Services;
using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class ReportDetailsPage : ContentPage, IQueryAttributable
{
    private readonly DatabaseService _database;
    private readonly SessionService _session;
    private int _reportId;
    private Report? _report;
    private string? _reporterEmail;
    private bool _hasVoted;
    private bool _busy;

    public ReportDetailsPage(DatabaseService database, SessionService session)
    {
        InitializeComponent();
        _database = database;
        _session = session;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("ReportId", out var value) &&
            int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out var id))
            _reportId = id;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadReportAsync();
    }

    private async Task LoadReportAsync()
    {
        if (_reportId <= 0)
        {
            ReportTitleLabel.Text = "Choose a report from the Community Reports page";
            VoteButton.IsEnabled = false;
            AdminControls.IsVisible = false;
            return;
        }

        try
        {
            _report = await _database.GetReportAsync(_reportId);
            if (_report is null)
            {
                ReportTitleLabel.Text = "Report no longer available";
                VoteButton.IsEnabled = false;
                AdminControls.IsVisible = false;
                return;
            }

            var email = _session.CurrentUserEmail;

            ReportTitleLabel.Text = _report.Title;
            ReportDescriptionLabel.Text = _report.Description;
            ReportCategoryLabel.Text = _report.Category;
            ReportSubmittedLabel.Text = "Submitted: " + _report.DateCreated.ToLocalTime().ToString("dd MMM yyyy");
            ReportStatusLabel.Text = "Status: " + _report.Status;
            ReportVotesLabel.Text = $"Community votes: {_report.Votes}";

            _reporterEmail = await _database.GetUserEmailByIdAsync(_report.UserId);
            MessageReporterButton.IsVisible = !string.IsNullOrWhiteSpace(_reporterEmail) &&
                !_reporterEmail.Equals(email, StringComparison.OrdinalIgnoreCase);

            VoteButton.IsEnabled = false;
            var voteTask = string.IsNullOrWhiteSpace(email)
                ? Task.FromResult(false)
                : _database.HasVotedForReportAsync(_reportId, email);
            var historyTask = _database.GetReportStatusHistoryAsync(_reportId);
            await Task.WhenAll(voteTask, historyTask);
            _hasVoted = await voteTask;
            VoteButton.IsEnabled = !_busy;
            VoteButton.Text = string.IsNullOrWhiteSpace(email) ? "Sign in to vote" :
                _hasVoted ? "Remove my vote" : "Support this report";

            var isAdmin = UserSession.IsAdmin;
            AdminControls.IsVisible = isAdmin;
            if (isAdmin) StatusPicker.SelectedItem = _report.Status;

            var history = await historyTask;
            HistoryLabel.Text = history.Count == 0
                ? "No status changes recorded yet."
                : string.Join("\n", history.Take(15).Select(c =>
                    $"{new DateTime(c.ChangedAtUtcTicks, DateTimeKind.Utc).ToLocalTime():dd MMM yyyy, h:mm tt}: " +
                    $"{c.PreviousStatus} → {c.NewStatus}"));
        }
        catch (Exception)
        {
            await DisplayAlert("Report unavailable", "Unable to load report details.", "OK");
        }
    }

    private async void OnVoteClicked(object sender, EventArgs e)
    {
        if (_busy || _report is null) return;
        var email = _session.CurrentUserEmail;
        if (string.IsNullOrWhiteSpace(email))
        {
            await Shell.Current.GoToAsync(nameof(LoginPage));
            return;
        }

        _busy = true;
        VoteButton.IsEnabled = false;
        try
        {
            bool changed = _hasVoted
                ? await _database.TryRemoveReportVoteAsync(_reportId, email)
                : await _database.TryAddReportVoteAsync(_reportId, email);
            if (!changed)
                await DisplayAlert("Vote unchanged", "Your vote could not be changed. Please refresh.", "OK");
        }
        catch (Exception)
        {
            await DisplayAlert("Voting failed", "Unable to save your vote. Please try again.", "OK");
        }
        finally
        {
            _busy = false;
            await LoadReportAsync();
        }
    }

    private async void OnUpdateStatusClicked(object sender, EventArgs e)
    {
        if (_busy || _report is null || StatusPicker.SelectedItem is not string status)
            return;
        var email = _session.CurrentUserEmail;
        if (string.IsNullOrWhiteSpace(email)) return;
        _busy = true;
        try
        {
            if (!await _database.TryUpdateReportStatusAsync(_reportId, status, email))
                await DisplayAlert("Status unchanged", "Only administrators can change a report to a different status.", "OK");
        }
        catch (Exception)
        {
            await DisplayAlert("Status update failed", "Could not save the status change.", "OK");
        }
        finally
        {
            _busy = false;
            await LoadReportAsync();
        }
    }

    private async void OnMessageReporterClicked(object sender, EventArgs e)
    {
        if (_report is null || string.IsNullOrWhiteSpace(_reporterEmail))
            return;

        if (UserSession.IsGuest)
        {
            await Shell.Current.GoToAsync(nameof(LoginPage));
            return;
        }

        var recipient = Uri.EscapeDataString(_reporterEmail);
        var prefill = Uri.EscapeDataString($"Hi! Regarding your report \"{_report.Title}\": ");
        await Shell.Current.GoToAsync($"//Messages?recipient={recipient}&prefill={prefill}");
    }
}