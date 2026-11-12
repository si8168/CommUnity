using CommUnity.Services;
using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class ReportsPage : ContentPage
{
    private readonly DatabaseService _database;
    private List<Report> _reports = new();

    public ReportsPage(DatabaseService database)
    {
        InitializeComponent();
        _database = database;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadReportsAsync(forceRefresh: false);
    }

    private async Task LoadReportsAsync(bool forceRefresh = false)
    {
        try
        {
            _reports = await _database.GetReportsAsync(forceRefresh);
            ApplyFilter();
        }
        catch (Exception ex)
        {
            if (Shell.Current?.CurrentPage == this)
                await DisplayAlert("Reports unavailable", $"Could not load reports: {ex.Message}", "OK");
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

    private async void OnNewReportClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync(nameof(ReportIssuePage));

    private async void OnDetailsClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: int id })
            await Shell.Current.GoToAsync(nameof(ReportDetailsPage),
                new Dictionary<string, object> { ["ReportId"] = id });
    }
}