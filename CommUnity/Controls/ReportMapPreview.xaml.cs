using CommUnity.Helpers;
using System.Globalization;
using System.Text.Json;

namespace CommUnity.Controls;

public partial class ReportMapPreview : ContentView
{
    private static readonly TimeSpan CacheAge = TimeSpan.FromDays(7);
    private int _renderVersion;
    private double? _latitude;
    private double? _longitude;
    private bool _rendererReady;

    public ReportMapPreview() => InitializeComponent();

    public Task ShowLocationAsync(double? latitude, double? longitude)
    {
        var valid = latitude.HasValue && longitude.HasValue &&
            GeoCoordinateHelper.IsMappable(latitude.Value, longitude.Value);
        if (!valid)
        {
            _renderVersion++;
            IsVisible = false;
            MapRendererWebView.IsVisible = false;
            return Task.CompletedTask;
        }
        if (IsVisible && _latitude == latitude && _longitude == longitude)
            return Task.CompletedTask;

        _latitude = latitude;
        _longitude = longitude;
        var version = ++_renderVersion;
        MapSnapshotImage.Source = null;
        MapSnapshotImage.IsVisible = false;
        AttributionLabel.IsVisible = false;
        CenterPin.IsVisible = true;
        MapMessage.Text = "Loading map preview...";
        MapMessage.IsVisible = true;
        IsVisible = true;
        var snapshotPath = SnapshotPath(latitude!.Value, longitude!.Value);
        if (File.Exists(snapshotPath) &&
            DateTime.UtcNow - File.GetLastWriteTimeUtc(snapshotPath) < CacheAge)
        {
            try
            {
                var bytes = File.ReadAllBytes(snapshotPath);
                if (bytes.Length > 500)
                {
                    MapSnapshotImage.Source = ImageSource.FromStream(() => new MemoryStream(bytes));
                    MapSnapshotImage.IsVisible = true;
                    AttributionLabel.Text = "OpenFreeMap © OpenMapTiles · OpenStreetMap";
                    AttributionLabel.IsVisible = true;
                    CenterPin.IsVisible = true;
                    MapMessage.IsVisible = false;
                    MapRendererWebView.IsVisible = false;
                    return Task.CompletedTask;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Report map cached snapshot] {ex}");
            }
        }
        MapRendererWebView.IsVisible = true;
        _ = WatchRendererAsync(version);
        if (_rendererReady)
            _ = StartCaptureAsync(version);
        else
            MapRendererWebView.Source = new UrlWebViewSource { Url = "report-map-snapshot.html" };
        return Task.CompletedTask;
    }

    private async void OnRendererNavigated(object sender, WebNavigatedEventArgs e)
    {
        _rendererReady = e.Result == WebNavigationResult.Success;
        if (!_latitude.HasValue || !_longitude.HasValue) return;
        if (_rendererReady)
            await StartCaptureAsync(_renderVersion);
        else
            ShowMapUnavailable(_renderVersion);
    }

    private async Task StartCaptureAsync(int version)
    {
        if (!_rendererReady || !_latitude.HasValue || !_longitude.HasValue) return;
        try
        {
            var lat = _latitude.Value.ToString("R", CultureInfo.InvariantCulture);
            var lon = _longitude.Value.ToString("R", CultureInfo.InvariantCulture);
            await MapRendererWebView.EvaluateJavaScriptAsync(
                $"renderReportMapSnapshot({lat}, {lon}, {version})");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Report map snapshot start] {ex}");
            ShowMapUnavailable(version);
        }
    }

    private async void OnRendererNavigating(object sender, WebNavigatingEventArgs e)
    {
        if (!Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) ||
            !uri.Scheme.Equals("communitysnapshot", StringComparison.OrdinalIgnoreCase)) return;
        e.Cancel = true;
        if (!int.TryParse(uri.AbsolutePath.Trim('/'), out var version) || version != _renderVersion)
            return;

        if (uri.Host == "live")
        {
            MapRendererWebView.IsVisible = true;
            CenterPin.IsVisible = true;
            MapMessage.IsVisible = false;
            AttributionLabel.Text = "OpenFreeMap © OpenMapTiles · OpenStreetMap";
            AttributionLabel.IsVisible = true;
            return;
        }

        if (uri.Host == "ready")
        {
            try
            {
                var response = await MapRendererWebView.EvaluateJavaScriptAsync("window.reportSnapshotData");
                var dataUrl = response?.Trim() ?? string.Empty;
                if (dataUrl.StartsWith('"'))
                    dataUrl = JsonSerializer.Deserialize<string>(dataUrl) ?? string.Empty;
                const string prefix = "data:image/png;base64,";
                if (!dataUrl.StartsWith(prefix, StringComparison.Ordinal) || dataUrl.Length > 8_000_000)
                    throw new InvalidDataException("The map snapshot was invalid or too large.");
                var bytes = Convert.FromBase64String(dataUrl[prefix.Length..]);
                if (version != _renderVersion) return;
                MapSnapshotImage.Source = ImageSource.FromStream(() => new MemoryStream(bytes));
                MapSnapshotImage.IsVisible = true;
                AttributionLabel.Text = "OpenFreeMap © OpenMapTiles · OpenStreetMap";
                AttributionLabel.IsVisible = true;
                CenterPin.IsVisible = true;
                MapMessage.IsVisible = false;
                MapRendererWebView.IsVisible = false;
                _ = CacheSnapshotAsync(bytes, _latitude!.Value, _longitude!.Value);
                return;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Report map snapshot] {ex}");
                MapRendererWebView.IsVisible = true;
                CenterPin.IsVisible = true;
                MapMessage.IsVisible = false;
                return;
            }
        }

        if (await HasRenderedMapCanvasAsync())
        {
            MapRendererWebView.IsVisible = true;
            CenterPin.IsVisible = true;
            MapMessage.IsVisible = false;
            AttributionLabel.Text = "OpenFreeMap © OpenMapTiles · OpenStreetMap";
            AttributionLabel.IsVisible = true;
            return;
        }

        ShowMapUnavailable(version);
    }

    private async Task<bool> HasRenderedMapCanvasAsync()
    {
        if (!_rendererReady) return false;
        try
        {
            var result = await MapRendererWebView.EvaluateJavaScriptAsync(
                "(() => { const c = document.querySelector('#map canvas'); return !!(c && c.width > 0 && c.height > 0); })()");
            return string.Equals(result?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private async Task WatchRendererAsync(int version)
    {
        await Task.Delay(TimeSpan.FromSeconds(35));
        if (version == _renderVersion && MapMessage.IsVisible)
            ShowMapUnavailable(version);
    }

    private static string SnapshotPath(double latitude, double longitude) =>
        Path.Combine(FileSystem.AppDataDirectory, "report-map-snapshots-v2",
            string.Format(CultureInfo.InvariantCulture, "{0:F6}_{1:F6}.png", latitude, longitude));

    private static async Task CacheSnapshotAsync(byte[] bytes, double latitude, double longitude)
    {
        try
        {
            var path = SnapshotPath(latitude, longitude);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, bytes);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Report map cache] {ex}"); }
    }

    private void ShowMapUnavailable(int version)
    {
        if (version != _renderVersion) return;
        MapRendererWebView.IsVisible = false;
        CenterPin.IsVisible = false;
        AttributionLabel.IsVisible = false;
        MapMessage.Text = "Map preview unavailable. Check your connection and try again.";
        MapMessage.IsVisible = true;
    }
}