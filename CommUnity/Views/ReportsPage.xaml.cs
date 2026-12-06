using CommUnity.Services;
using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class ReportsPage : ContentPage
{
    private readonly DatabaseService _database;
    private readonly LocationService _locationService;
    private readonly BackgroundDataSyncService _backgroundSync;
    private List<Report> _reports = new();
    private bool _loadingReports;

    public ReportsPage(DatabaseService database, LocationService locationService,
        BackgroundDataSyncService backgroundSync)
    {
        InitializeComponent();
        _database = database;
        _locationService = locationService;
        _backgroundSync = backgroundSync;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _backgroundSync.ReportsUpdated += OnBackgroundReportsUpdated;
        await LoadReportsAsync(forceRefresh: true);
    }

    protected override void OnDisappearing()
    {
        _backgroundSync.ReportsUpdated -= OnBackgroundReportsUpdated;
        base.OnDisappearing();
    }

    private void OnBackgroundReportsUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Shell.Current?.CurrentPage != this || _loadingReports) return;
            try
            {
                _reports = await _database.GetCachedReportsAsync();
                ApplyFilter();
                ReportsCollectionView.IsVisible = true;
                ReportsSyncStatusLabel.Text = $"{_reports.Count} reports loaded from API.";
                if (await _locationService.GetRecentLocationForCacheAsync() is null)
                    ReportsSyncStatusLabel.Text += " Save nearby keeps reports within 20 km on this device.";
                ReportsSyncStatusLabel.IsVisible = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Reports view refresh] {ex}");
            }
        });

    private async Task LoadReportsAsync(bool forceRefresh = false)
    {
        if (_loadingReports) return;
        _loadingReports = true;
        RefreshReportsButton.IsEnabled = false;
        _reports = new List<Report>();
        ApplyFilter();
        ReportsCollectionView.IsVisible = false;
        ReportsSyncStatusLabel.Text = "Loading all reports from the API...";
        ReportsSyncStatusLabel.IsVisible = true;
        try
        {
            _reports = await _database.GetReportsAsync(forceRefresh, requireServerData: true);
            ApplyFilter();
            ReportsCollectionView.IsVisible = true;
            ReportsSyncStatusLabel.Text = $"{_reports.Count} reports loaded from API.";
            if (await _locationService.GetRecentLocationForCacheAsync() is null)
                ReportsSyncStatusLabel.Text += " Save nearby keeps reports within 20 km on this device.";
            ReportsSyncStatusLabel.IsVisible = true;
        }
        catch (Exception ex)
        {
            ReportsSyncStatusLabel.Text = "Could not load the full report list from the API.";
            ReportsSyncStatusLabel.IsVisible = true;
            if (Shell.Current?.CurrentPage == this)
                await DisplayAlert("Reports unavailable", $"Could not load reports: {ex.Message}", "OK");
        }
        finally
        {
            _loadingReports = false;
            RefreshReportsButton.IsEnabled = true;
        }
    }

    private void ApplyFilter()
    {
        if (ReportsCollectionView is null || StatusFilterPicker is null) return;
        var status = StatusFilterPicker.SelectedItem?.ToString();
        ReportsCollectionView.ItemsSource = _reports
            .Where(r => status is null or "All" ||
                        string.Equals(r.Status, status, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.DateSubmitted)
            .ThenByDescending(r => r.Votes)
            .ToList();
    }

    private void OnFilterChanged(object sender, EventArgs e) => ApplyFilter();

    private async void OnRefreshClicked(object sender, EventArgs e) => await LoadReportsAsync(true);

    private async void OnSaveNearbyClicked(object sender, EventArgs e)
    {
        SaveNearbyReportsButton.IsEnabled = false;
        try
        {
            if (await _locationService.GetCurrentLocationAsync() is null)
            {
                await DisplayAlert("Location unavailable", "Enable location to save nearby reports.", "OK");
                return;
            }

            var savedCount = await _database.SaveNearbyReportsAsync();
            ReportsSyncStatusLabel.Text = savedCount is int count
                ? $"{count} nearby report(s) saved for faster loading."
                : "Nearby reports could not be saved on this device.";
            ReportsSyncStatusLabel.IsVisible = true;
        }
        catch (Exception)
        {
            await DisplayAlert("Location unavailable", "Location permission was denied or unavailable.", "OK");
        }
        finally
        {
            SaveNearbyReportsButton.IsEnabled = true;
        }
    }

    private async void OnNewReportClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync($"//{nameof(ReportIssuePage)}");

    private async void OnDetailsClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: int id })
            await Shell.Current.GoToAsync(nameof(ReportDetailsPage),
                new Dictionary<string, object> { ["ReportId"] = id });
    }
}