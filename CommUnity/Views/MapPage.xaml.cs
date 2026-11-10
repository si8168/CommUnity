using System.Globalization;
using System.Text.Json;
using CommUnity.Helpers;
using CommUnity.Services;
using Microsoft.Maui.Controls;

namespace CommUnity.Views;

public partial class MapPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly LocationService _locationService;
    private bool _mapReady;
    private List<MapPinData> _pins = new();

    public MapPage(DatabaseService databaseService, LocationService locationService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _locationService = locationService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RefreshPinsAsync();
    }

    private async Task RefreshPinsAsync(bool forceRefresh = false)
    {
        try
        {
            var reportsTask = _databaseService.GetReportsAsync(forceRefresh);
            var requestsTask = _databaseService.GetCareRequestsAsync(forceRefresh);
            await Task.WhenAll(reportsTask, requestsTask);
            var reports = await reportsTask;
            var requests = await requestsTask;

            _pins = reports
                .Where(r => GeoCoordinateHelper.IsMappable(r.Latitude, r.Longitude))
                .Select(r => new MapPinData(r.Id, "Report", r.Title, r.Description, r.Category,
                    r.Status, r.Latitude, r.Longitude))
                .Concat(requests
                    .Where(r => r.Latitude.HasValue && r.Longitude.HasValue &&
                                GeoCoordinateHelper.IsMappable(r.Latitude.Value, r.Longitude.Value))
                    .Select(r => new MapPinData(r.Id, "Care request", r.Title, r.Description, r.Category,
                        r.Status, r.Latitude!.Value, r.Longitude!.Value)))
                .ToList();

            var missing = reports.Count + requests.Count - _pins.Count;
            MapStatusLabel.Text = $"{_pins.Count} mapped item(s)" +
                (missing > 0 ? $" · {missing} item(s) have no valid coordinates" : "");
            await DrawPinsAsync();
        }
        catch (Exception ex)
        {
            MapStatusLabel.Text = "Unable to load map pins.";
            await DisplayAlert("Map error", ex.Message, "OK");
        }
    }

    private async Task DrawPinsAsync()
    {
        if (!_mapReady)
            return;

        // System.Text.Json escapes user-provided strings before they enter JavaScript.
        var json = JsonSerializer.Serialize(_pins.Select(p => new
        {
            id = p.Id, kind = p.Kind, title = p.Title, description = p.Description,
            category = p.Category, status = p.Status,
            latitude = p.Latitude, longitude = p.Longitude
        }));
        var script = $"renderCommunityPins({json}, " +
            $"{(ShowReports.IsChecked ? "true" : "false")}, " +
            $"{(ShowCareRequests.IsChecked ? "true" : "false")})";
        await CommunityWebView.EvaluateJavaScriptAsync(script);
    }

    private async void OnMapNavigated(object sender, WebNavigatedEventArgs e)
    {
        if (e.Result != WebNavigationResult.Success)
        {
            MapStatusLabel.Text = "Map could not load. Check internet connectivity.";
            return;
        }
        _mapReady = true;
        await DrawPinsAsync();
    }

    private async void OnMapNavigating(object sender, WebNavigatingEventArgs e)
    {
        // Custom local URI bridges a map marker to the native report details page.
        if (!Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) ||
            !uri.Scheme.Equals("community", StringComparison.OrdinalIgnoreCase))
            return;

        e.Cancel = true;
        if (uri.Host == "report" &&
            int.TryParse(uri.AbsolutePath.Trim('/'), out var reportId) && reportId > 0)
        {
            await Shell.Current.GoToAsync(nameof(ReportDetailsPage),
                new Dictionary<string, object> { ["ReportId"] = reportId });
        }
    }

    private async void OnBrowseReportsClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync(nameof(ReportsPage));

    private async void OnFiltersChanged(object sender, CheckedChangedEventArgs e)
    {
        if (CommunityWebView is not null)
            await DrawPinsAsync();
    }

    private async void OnRefreshClicked(object sender, EventArgs e) =>
        await RefreshPinsAsync(true);

    private async void OnLocateClicked(object sender, EventArgs e)
    {
        try
        {
            var location = await _locationService.GetCurrentLocationAsync();
            if (location is null)
            {
                await DisplayAlert("Location unavailable",
                    "Location is off or unavailable on this device. You can still browse existing pins.", "OK");
                return;
            }

            if (_mapReady)
            {
                var latitude = location.Latitude.ToString(CultureInfo.InvariantCulture);
                var longitude = location.Longitude.ToString(CultureInfo.InvariantCulture);
                await CommunityWebView.EvaluateJavaScriptAsync(
                    $"showCommunityLocation({latitude}, {longitude})");
            }
        }
        catch (Exception ex) when (ex is PermissionException or FeatureNotSupportedException)
        {
            await DisplayAlert("Location permission", "Allow location access in device settings to use this feature.", "OK");
        }
        catch (Exception)
        {
            await DisplayAlert("Location unavailable", "Could not determine your position. Please try again.", "OK");
        }
    }

    private sealed record MapPinData(int Id, string Kind, string Title, string Description,
        string Category, string Status, double Latitude, double Longitude);
}
