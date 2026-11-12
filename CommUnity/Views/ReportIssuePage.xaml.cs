using System.Globalization;
using CommUnity.Services;
using CommUnity.ViewModels;

namespace CommUnity.Views;

public partial class ReportIssuePage : ContentPage
{
    private readonly LocationService _locationService;
    private readonly BackgroundDataSyncService _backgroundSync;
    private readonly ReportIssueViewModel _viewModel;

    public ReportIssuePage(ReportIssueViewModel viewModel, LocationService locationService,
        BackgroundDataSyncService backgroundSync)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _locationService = locationService;
        _backgroundSync = backgroundSync;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _backgroundSync.ReportsUpdated += OnBackgroundReportsUpdated;
        await _viewModel.LoadReportsAsync();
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

    private async void OnUseLocationClicked(object sender, EventArgs e)
    {
        UseLocationButton.IsEnabled = false;
        try
        {
            var location = await _locationService.GetCurrentLocationAsync();
            if (location is null)
            {
                await DisplayAlert("Location unavailable", "Enter coordinates manually, or save without a map pin.", "OK");
                return;
            }
            LatitudeEntry.Text = location.Latitude.ToString("F6", CultureInfo.InvariantCulture);
            LongitudeEntry.Text = location.Longitude.ToString("F6", CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            await DisplayAlert("Location unavailable", "Location permission was denied or unavailable.", "OK");
        }
        finally
        {
            UseLocationButton.IsEnabled = true;
        }
    }
}
