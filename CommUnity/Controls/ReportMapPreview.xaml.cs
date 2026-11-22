using System.Globalization;
using System.Text.Json;
using CommUnity.Helpers;

namespace CommUnity.Controls;

public partial class ReportMapPreview : ContentView
{
    private const int Zoom = 15;
    private const int TileSize = 256;
    private const int PreviewWidth = 280;
    private const int PreviewHeight = 180;
    private static readonly TimeSpan CacheAge = TimeSpan.FromDays(7);
    private static readonly SemaphoreSlim TileRequests = new(2, 2);
    private static readonly HttpClient TileClient = CreateTileClient();
    private readonly List<Image> _tileImages = new();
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
        foreach (var image in _tileImages) TileCanvas.Children.Remove(image);
        _tileImages.Clear();
        MapSnapshotImage.Source = null;
        MapSnapshotImage.IsVisible = false;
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
        else if (MapRendererWebView.Source is null)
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
            await ShowRasterFallbackAsync(_renderVersion);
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
            await ShowRasterFallbackAsync(version);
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
            MapMessage.IsVisible = false;
            AttributionLabel.Text = "OpenFreeMap © OpenMapTiles · OpenStreetMap";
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
                MapMessage.IsVisible = false;
                MapRendererWebView.IsVisible = false;
                _ = CacheSnapshotAsync(bytes, _latitude!.Value, _longitude!.Value);
                return;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Report map snapshot] {ex}");
                MapRendererWebView.IsVisible = true;
                MapMessage.IsVisible = false;
                return;
            }
        }
        await ShowRasterFallbackAsync(version);
    }

    private async Task WatchRendererAsync(int version)
    {
        await Task.Delay(TimeSpan.FromSeconds(25));
        if (version == _renderVersion && MapMessage.IsVisible)
            await ShowRasterFallbackAsync(version);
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

    private async Task ShowRasterFallbackAsync(int version)
    {
        if (version != _renderVersion || !_latitude.HasValue || !_longitude.HasValue) return;
        MapRendererWebView.IsVisible = false;
        AttributionLabel.Text = "© OpenStreetMap contributors";
        const double maxMercatorLatitude = 85.05112878;
        var lat = Math.Clamp(_latitude.Value, -maxMercatorLatitude, maxMercatorLatitude);
        var lon = _longitude.Value;
        var tileCount = 1 << Zoom;
        var worldX = (lon + 180) / 360 * tileCount * TileSize;
        var sinLatitude = Math.Sin(lat * Math.PI / 180);
        var worldY = (0.5 - Math.Log((1 + sinLatitude) / (1 - sinLatitude)) /
            (4 * Math.PI)) * tileCount * TileSize;
        var centerTileX = (int)Math.Floor(worldX / TileSize);
        var centerTileY = (int)Math.Floor(worldY / TileSize);
        var offsetX = worldX - centerTileX * TileSize;
        var offsetY = worldY - centerTileY * TileSize;

        var visibleTiles = new List<(int X, int Y, double Left, double Top)>();
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var left = PreviewWidth / 2d - offsetX + dx * TileSize;
            var top = PreviewHeight / 2d - offsetY + dy * TileSize;
            var tileY = centerTileY + dy;
            if (left >= PreviewWidth || left + TileSize <= 0 ||
                top >= PreviewHeight || top + TileSize <= 0 ||
                tileY < 0 || tileY >= tileCount) continue;
            var tileX = ((centerTileX + dx) % tileCount + tileCount) % tileCount;
            visibleTiles.Add((tileX, tileY, left, top));
        }

        var tiles = await Task.WhenAll(visibleTiles.Select(async tile =>
            (Tile: tile, Path: await GetTileAsync(tile.X, tile.Y))));
        if (version != _renderVersion) return;
        foreach (var (tile, path) in tiles)
        {
            if (path is null) continue;
            var image = new Image { Source = ImageSource.FromFile(path), Aspect = Aspect.Fill };
            AbsoluteLayout.SetLayoutBounds(image, new Rect(tile.Left, tile.Top, TileSize, TileSize));
            TileCanvas.Children.Insert(0, image);
            _tileImages.Add(image);
        }
        MapMessage.Text = "Map preview unavailable offline.";
        MapMessage.IsVisible = _tileImages.Count == 0;
    }

    private static HttpClient CreateTileClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CommUnity/1.0 (com.companyname.community)");
        return client;
    }

    private static async Task<string?> GetTileAsync(int x, int y)
    {
        var directory = Path.Combine(FileSystem.AppDataDirectory, "report-map-tiles");
        var path = Path.Combine(directory, $"{Zoom}-{x}-{y}.png");
        if (File.Exists(path) && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < CacheAge)
            return path;

        await TileRequests.WaitAsync();
        try
        {
            if (File.Exists(path) && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < CacheAge)
                return path;
            using var response = await TileClient.GetAsync(
                $"https://tile.openstreetmap.org/{Zoom}/{x}/{y}.png");
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentType?.MediaType != "image/png")
                throw new InvalidDataException("The map tile was not a PNG image.");
            var bytes = await response.Content.ReadAsByteArrayAsync();
            if (bytes.Length is < 100 or > 1_000_000)
                throw new InvalidDataException("The map tile had an unexpected size.");
            Directory.CreateDirectory(directory);
            var tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await File.WriteAllBytesAsync(tempPath, bytes);
                File.Move(tempPath, path, true);
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
            return path;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Report map tile] {ex}");
            return File.Exists(path) ? path : null;
        }
        finally { TileRequests.Release(); }
    }
}
