using System.Globalization;
using CommUnity.Helpers;
using CommUnity.Services;
using CommUnity.ViewModels;

namespace CommUnity.Views;

public partial class ReportIssuePage : ContentPage
{
    private readonly BackgroundDataSyncService _backgroundSync;
    private readonly ReportIssueViewModel _viewModel;

    public ReportIssuePage(ReportIssueViewModel viewModel, BackgroundDataSyncService backgroundSync)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _backgroundSync = backgroundSync;
        BindingContext = viewModel;
        LocationPicker.LocationChanged += (_, _) =>
        {
            _viewModel.Latitude = LocationPicker.SelectedLatitude?.ToString("R", CultureInfo.InvariantCulture) ?? string.Empty;
            _viewModel.Longitude = LocationPicker.SelectedLongitude?.ToString("R", CultureInfo.InvariantCulture) ?? string.Empty;
        };
        _viewModel.ReportSubmitted += OnReportSubmitted;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _backgroundSync.ReportsUpdated += OnBackgroundReportsUpdated;
        var locationTask = LocationPicker.StartAsync(true);
        await _viewModel.LoadReportsAsync();
        await locationTask;
    }

    protected override void OnDisappearing()
    {
        _backgroundSync.ReportsUpdated -= OnBackgroundReportsUpdated;
        base.OnDisappearing();
    }

    private void OnBackgroundReportsUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Shell.Current?.CurrentPage == this)
                await _viewModel.LoadReportsAsync();
        });

    private async void OnReportSubmitted(object? sender, EventArgs e)
    {
        UnityPointsNotificationService.SetPendingPointsReason(
            UserSession.CurrentUser,
            "posting a report");
        await LocationPicker.StartAsync(true);
    }

    private async void OnRecentReportTapped(object sender, TappedEventArgs e)
    {
        if (e.Parameter is int id && id > 0)
            await Shell.Current.GoToAsync(nameof(ReportDetailsPage),
                new Dictionary<string, object> { ["ReportId"] = id });
    }
}