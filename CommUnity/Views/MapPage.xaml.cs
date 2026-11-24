using System.Globalization;
using System.Text.Json;
using CommUnity.Helpers;
using CommUnity.Services;
using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class MapPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly LocationService _locationService;
    private readonly BackgroundDataSyncService _backgroundSync;
    private bool _mapDocumentLoaded;
    private bool _mapNavigationFailed;
    private bool _refreshingPins;
    private List<MapPinData> _pins = new();

    public MapPage(DatabaseService databaseService, LocationService locationService,
        BackgroundDataSyncService backgroundSync)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _locationService = locationService;
        _backgroundSync = backgroundSync;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        ThemePreviewHelper.ThemeChanged += OnThemeChanged;
        _backgroundSync.ReportsUpdated += OnBackgroundReportsUpdated;
        _backgroundSync.DataUpdated += OnBackgroundDataUpdated;
        await ApplyMapThemeAsync();
        await RefreshPinsAsync();
    }

    protected override void OnDisappearing()
    {
        ThemePreviewHelper.ThemeChanged -= OnThemeChanged;
        _backgroundSync.ReportsUpdated -= OnBackgroundReportsUpdated;
        _backgroundSync.DataUpdated -= OnBackgroundDataUpdated;
        base.OnDisappearing();
    }

    private void OnBackgroundReportsUpdated(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Shell.Current?.CurrentPage != this) return;
            try { await RefreshPinsAsync(showCachedFirst: false); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Map reports refresh] {ex}"); }
        });

    private void OnBackgroundDataUpdated(BackgroundDataKind kind)
    {
        if (kind != BackgroundDataKind.CareRequests) return;
        OnBackgroundReportsUpdated(this, EventArgs.Empty);
    }

    private async void OnThemeChanged() => await ApplyMapThemeAsync();

    private Task ApplyMapThemeAsync()
    {
        var resources = Application.Current!.Resources;
        string ColorHex(string key)
        {
            var color = (Color)resources[key];
            return $"#{(byte)Math.Round(color.Red * 255):X2}{(byte)Math.Round(color.Green * 255):X2}{(byte)Math.Round(color.Blue * 255):X2}";
        }

        var palette = JsonSerializer.Serialize(new
        {
            dark = ThemePreviewHelper.IsDarkMode,
            background = ColorHex("ThemeBackgroundColor"),
            surface = ColorHex("ThemeSurfaceColor"),
            text = ColorHex("ThemeTextColor"),
            muted = ColorHex("ThemeMutedTextColor"),
            border = ColorHex("ThemeBorderColor"),
            accent = ColorHex("ThemeAccentColor"),
            link = ColorHex("ThemeLinkColor"),
            report = ColorHex("MapReportColor"),
            care = ColorHex("MapCareRequestColor"),
            location = ColorHex("MapLocationColor")
        });
        return EvaluateMapScriptAsync($"setCommunityTheme({palette})");
    }

    private async Task RefreshPinsAsync(bool forceRefresh = false, bool showCachedFirst = true)
    {
        if (_refreshingPins)
            return;

        _refreshingPins = true;
        RefreshMapButton.IsEnabled = false;
        MapStatusLabel.Text = "Loading community pins...";

        try
        {
            List<Report> reports = new();
            List<CareRequest> requests = new();
            string? warning = null;
            var reportsFromApi = false;

            var cachedReports = await _databaseService.GetNearbyCachedReportsAsync();
            reports = cachedReports;
            if (showCachedFirst && cachedReports.Count > 0)
            {
                _pins = ReportPins(cachedReports).ToList();
                MapStatusLabel.Text = $"{_pins.Count} saved report pin(s) · checking for updates...";
                await DrawPinsAsync();
            }

            var reportsTask = _databaseService.GetReportsAsync(forceRefresh,
                requireServerData: true);
            var requestsTask = _databaseService.GetCareRequestsAsync(forceRefresh);

            try
            {
                reports = await reportsTask;
                reportsFromApi = true;
                if (_databaseService.ReportsRefreshFailed)
                    warning = reports.Count > 0 ? "Reports: showing saved data" : "Reports unavailable";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Map reports API] {ex}");
                warning = cachedReports.Count > 0
                    ? "Reports: showing nearby saved pins; API unavailable"
                    : "Reports unavailable";
            }

            try
            {
                requests = await requestsTask;
            }
            catch (Exception ex)
            {
                warning ??= $"Care requests: {ex.Message}";
            }

            _pins = ReportPins(reports)
                .Concat(requests
                    .Where(r => r.Latitude.HasValue && r.Longitude.HasValue &&
                                GeoCoordinateHelper.IsMappable(r.Latitude.Value, r.Longitude.Value))
                    .Select(r => new MapPinData(r.Id, "Care request", r.Title, r.Description, r.Category,
                        r.Status, r.Latitude!.Value, r.Longitude!.Value)))
                .ToList();

            var missing = reports.Count + requests.Count - _pins.Count;
            MapStatusLabel.Text = _pins.Count == 1 ? "1 item on the map" : $"{_pins.Count} items on the map";
            if (missing > 0)
                MapStatusLabel.Text += $" · {missing} without a map pin";
            if (reportsFromApi)
                MapStatusLabel.Text += " · reports from API";
            if (warning is not null)
                MapStatusLabel.Text += $" ({warning})";

            await DrawPinsAsync();
        }
        finally
        {
            _refreshingPins = false;
            RefreshMapButton.IsEnabled = true;
        }
    }

    private static IEnumerable<MapPinData> ReportPins(IEnumerable<Report> reports) =>
        reports
            .Where(report => report.Latitude.HasValue && report.Longitude.HasValue &&
                             GeoCoordinateHelper.IsMappable(report.Latitude.Value, report.Longitude.Value))
            .Select(report => new MapPinData(report.Id, "Report", report.Title, report.Description,
                report.Category, report.Status, report.Latitude!.Value, report.Longitude!.Value,
                report.AuthorDisplayName));

    private Task DrawPinsAsync()
    {
        var json = JsonSerializer.Serialize(_pins.Select(p => new
        {
            id = p.Id,
            kind = p.Kind,
            title = p.Title,
            authorDisplayName = p.AuthorDisplayName,
            description = p.Description,
            category = p.Category,
            status = p.Status,
            latitude = p.Latitude,
            longitude = p.Longitude
        }));

        var script = $"renderCommunityPins({json}, " +
            $"{(ShowReports.IsChecked ? "true" : "false")}, " +
            $"{(ShowCareRequests.IsChecked ? "true" : "false")})";
        return EvaluateMapScriptAsync(script);
    }

    private async Task EvaluateMapScriptAsync(string script)
    {
        if (!_mapDocumentLoaded)
            return;

        try
        {
            await CommunityWebView.EvaluateJavaScriptAsync(script);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Community map] {ex}");
        }
    }

    private async void OnMapNavigated(object sender, WebNavigatedEventArgs e)
    {
        _mapDocumentLoaded = e.Result == WebNavigationResult.Success;
        _mapNavigationFailed = !_mapDocumentLoaded;
        if (_mapNavigationFailed)
            return;

        await ApplyMapThemeAsync();
        await DrawPinsAsync();
    }

    private async void OnMapNavigating(object sender, WebNavigatingEventArgs e)
    {
        if (!Uri.TryCreate(e.Url, UriKind.Absolute, out var uri))
            return;

        if (_mapDocumentLoaded && uri.Scheme is "http" or "https")
        {
            e.Cancel = true;
            try
            {
                await Launcher.Default.OpenAsync(uri);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Map attribution link] {ex}");
            }
            return;
        }

        if (!uri.Scheme.Equals("community", StringComparison.OrdinalIgnoreCase))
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
        if (CommunityWebView is not null) await DrawPinsAsync();
    }

    private async void OnRefreshClicked(object sender, EventArgs e)
    {
        if (_mapNavigationFailed)
        {
            _mapNavigationFailed = false;
            CommunityWebView.Source = new UrlWebViewSource { Url = "community-map.html" };
        }
        else
        {
            await EvaluateMapScriptAsync("retryCommunityMap()");
        }
        await RefreshPinsAsync(true);
    }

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

            var latitude = location.Latitude.ToString(CultureInfo.InvariantCulture);
            var longitude = location.Longitude.ToString(CultureInfo.InvariantCulture);
            await EvaluateMapScriptAsync($"showCommunityLocation({latitude}, {longitude})");
            try { await _databaseService.SaveNearbyReportsAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Nearby reports cache] {ex}"); }
        }
        catch (Exception ex)
        {
            MapStatusLabel.Text = $"Location unavailable: {ex.Message}";
        }
    }

    private sealed record MapPinData(int Id, string Kind, string Title, string Description,
        string Category, string Status, double Latitude, double Longitude, string? AuthorDisplayName = null);
}
