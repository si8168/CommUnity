using System.Globalization;
using CommUnity.Helpers;

namespace CommUnity.Controls;

public partial class ReportMapPreview : ContentView
{
    private int _renderVersion;
    private double? _latitude;
    private double? _longitude;
    private bool _rendererReady;
    private bool _mapFailed;

    public ReportMapPreview() => InitializeComponent();

    public Task ShowLocationAsync(double? latitude, double? longitude)
    {
        var valid = latitude.HasValue && longitude.HasValue &&
            GeoCoordinateHelper.IsMappable(latitude.Value, longitude.Value);
        if (!valid)
        {
            _renderVersion++;
            _mapFailed = false;
            IsVisible = false;
            MapRendererWebView.IsVisible = false;
            return Task.CompletedTask;
        }
        if (IsVisible && _latitude == latitude && _longitude == longitude && !_mapFailed)
            return Task.CompletedTask;

        _latitude = latitude;
        _longitude = longitude;
        var version = ++_renderVersion;
        _mapFailed = false;
        MapPinMarker.IsVisible = false;
        AttributionLabel.IsVisible = false;
        MapMessage.Text = "Loading map preview...";
        MapMessage.IsVisible = true;
        IsVisible = true;
        MapRendererWebView.IsVisible = true;
        _ = WatchRendererAsync(version);
        if (_rendererReady)
            _ = StartMapAsync(version);
        else
            MapRendererWebView.Source = new UrlWebViewSource { Url = "report-map-snapshot.html" };
        return Task.CompletedTask;
    }

    private async void OnRendererNavigated(object sender, WebNavigatedEventArgs e)
    {
        if (e.Result == WebNavigationResult.Cancel)
            return;
        if (Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) &&
            uri.Scheme.Equals("communitymap", StringComparison.OrdinalIgnoreCase))
            return;

        _rendererReady = e.Result == WebNavigationResult.Success;
        if (!_rendererReady)
            System.Diagnostics.Debug.WriteLine($"[Report map navigation] {e.Result}: {e.Url}");
        if (!_latitude.HasValue || !_longitude.HasValue) return;
        if (_rendererReady)
            await StartMapAsync(_renderVersion);
        else
            ShowMapUnavailable(_renderVersion);
    }

    private async Task StartMapAsync(int version)
    {
        if (!_rendererReady || !_latitude.HasValue || !_longitude.HasValue) return;
        try
        {
            var lat = _latitude.Value.ToString("R", CultureInfo.InvariantCulture);
            var lon = _longitude.Value.ToString("R", CultureInfo.InvariantCulture);
            await MapRendererWebView.EvaluateJavaScriptAsync(
                $"renderReportMapPreview({lat}, {lon}, {version})");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Report map start] {ex}");
            ShowMapUnavailable(version);
        }
    }

    private async void OnRendererNavigating(object sender, WebNavigatingEventArgs e)
    {
        if (!Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) ||
            !uri.Scheme.Equals("communitymap", StringComparison.OrdinalIgnoreCase)) return;
        e.Cancel = true;
        if (!int.TryParse(uri.AbsolutePath.Trim('/'), out var version) || version != _renderVersion)
            return;

        if (uri.Host == "ready")
        {
            _mapFailed = false;
            MapMessage.IsVisible = false;
            MapPinMarker.IsVisible = true;
            AttributionLabel.IsVisible = true;
            return;
        }

        try
        {
            var reason = await MapRendererWebView.EvaluateJavaScriptAsync("window.reportMapError");
            System.Diagnostics.Debug.WriteLine($"[Report map render failed] {reason}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Report map error detail] {ex}");
        }
        ShowMapUnavailable(version);
    }

    private async Task WatchRendererAsync(int version)
    {
        await Task.Delay(TimeSpan.FromSeconds(25));
        if (version == _renderVersion && MapMessage.IsVisible)
            ShowMapUnavailable(version);
    }

    private void ShowMapUnavailable(int version)
    {
        if (version != _renderVersion) return;
        _mapFailed = true;
        _rendererReady = false;
        MapRendererWebView.IsVisible = false;
        MapPinMarker.IsVisible = false;
        AttributionLabel.IsVisible = false;
        MapMessage.Text = "Map preview unavailable. Tap to retry.";
        MapMessage.IsVisible = true;
    }

    private async void OnRetryMapTapped(object sender, TappedEventArgs e)
    {
        if (_mapFailed)
            await ShowLocationAsync(_latitude, _longitude);
    }
}
