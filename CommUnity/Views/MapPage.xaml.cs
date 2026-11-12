using System.Globalization;
using System.Text.Json;
using CommUnity.Services;
using CommUnity.Shared.Models;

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
        await RefreshPinsAsync(forceRefresh: true);
    }

    private async Task RefreshPinsAsync(bool forceRefresh = false)
    {
        MapStatusLabel.Text = "Loading community pins...";

        List<Report> reports = new();
        List<CareRequest> requests = new();
        string? warning = null;

        try
        {
            reports = await _databaseService.GetReportsAsync(forceRefresh);
        }
        catch (Exception ex)
        {
            warning = $"Reports: {ex.Message}";
        }

        try
        {
            requests = await _databaseService.GetCareRequestsAsync(forceRefresh);
        }
        catch (Exception ex)
        {
            warning ??= $"Care requests: {ex.Message}";
        }

        _pins = reports
            .Where(r => r.Latitude != 0 && r.Longitude != 0)
            .Select(r => new MapPinData(r.Id, "Report", r.Title, r.Description, r.Category,
                r.Status, r.Latitude, r.Longitude))
            .Concat(requests
                .Where(r => r.Latitude.HasValue && r.Longitude.HasValue && r.Latitude.Value != 0 && r.Longitude.Value != 0)
                .Select(r => new MapPinData(r.Id, "Care request", r.Title, r.Description, r.Category,
                    r.Status, r.Latitude!.Value, r.Longitude!.Value)))
            .ToList();

        MapStatusLabel.Text = warning is null
            ? $"{_pins.Count} mapped item(s)"
            : $"{_pins.Count} mapped item(s) · {warning}";

        await DrawPinsAsync();
    }

    private async Task DrawPinsAsync()
    {
        if (!_mapReady) return;

        var json = JsonSerializer.Serialize(_pins.Select(p => new
        {
            id = p.Id,
            kind = p.Kind,
            title = p.Title,
            description = p.Description,
            category = p.Category,
            status = p.Status,
            latitude = p.Latitude,
            longitude = p.Longitude
        }));

        var script = $"renderCommunityPins({json}, " +
            $"{(ShowReports.IsChecked ? "true" : "false")}, " +
            $"{(ShowCareRequests.IsChecked ? "true" : "false")})";

        await CommunityWebView.EvaluateJavaScriptAsync(script);
    }

    private async void OnMapNavigated(object sender, WebNavigatedEventArgs e)
    {
        if (e.Result == WebNavigationResult.Success)
        {
            _mapReady = true;
            await DrawPinsAsync();
        }
    }

    private async void OnMapNavigating(object sender, WebNavigatingEventArgs e)
    {
        if (Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) &&
            uri.Scheme.Equals("community", StringComparison.OrdinalIgnoreCase))
        {
            e.Cancel = true;
            if (uri.Host == "report" && int.TryParse(uri.AbsolutePath.Trim('/'), out var reportId) && reportId > 0)
            {
                await Shell.Current.GoToAsync(nameof(ReportDetailsPage),
                    new Dictionary<string, object> { ["ReportId"] = reportId });
            }
        }
    }

    private async void OnBrowseReportsClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync(nameof(ReportsPage));

    private async void OnFiltersChanged(object sender, CheckedChangedEventArgs e)
    {
        if (CommunityWebView is not null) await DrawPinsAsync();
    }

    private async void OnRefreshClicked(object sender, EventArgs e) =>
        await RefreshPinsAsync(true);

    private async void OnLocateClicked(object sender, EventArgs e)
    {
        try
        {
            var location = await _locationService.GetCurrentLocationAsync();
            if (location != null && _mapReady)
            {
                var lat = location.Latitude.ToString(CultureInfo.InvariantCulture);
                var lng = location.Longitude.ToString(CultureInfo.InvariantCulture);
                await CommunityWebView.EvaluateJavaScriptAsync($"showCommunityLocation({lat}, {lng})");
            }
        }
        catch (Exception ex)
        {
            MapStatusLabel.Text = $"Location unavailable: {ex.Message}";
        }
    }

    private sealed record MapPinData(int Id, string Kind, string Title, string Description,
        string Category, string Status, double Latitude, double Longitude);
}