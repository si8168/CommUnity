using System.Globalization;
using System.Text.Json;
using CommUnity.Helpers;
using CommUnity.Services;

namespace CommUnity.Controls;

public partial class LocationPickerView : ContentView
{
    private const double RadiusKilometers = 1;
    private readonly LocationService _locationService;
    private double? _originLatitude;
    private double? _originLongitude;
    private bool _mapReady;
    private bool _started;
    private bool _locating;
    private bool _hasRefinedPin;

    public double? SelectedLatitude { get; private set; }
    public double? SelectedLongitude { get; private set; }
    public event EventHandler? LocationChanged;

    public LocationPickerView()
    {
        InitializeComponent();
        _locationService = IPlatformApplication.Current!.Services.GetRequiredService<LocationService>();
        Loaded += (_, _) => ThemePreviewHelper.ThemeChanged += OnThemeChanged;
        Unloaded += (_, _) => ThemePreviewHelper.ThemeChanged -= OnThemeChanged;
    }

    private async void OnThemeChanged() => await ApplyThemeAsync();

    private async Task ApplyThemeAsync()
    {
        if (!_mapReady || Application.Current is null) return;
        var resources = Application.Current.Resources;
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
            accent = ColorHex("ThemeAccentColor"),
            location = ColorHex("MapLocationColor")
        });
        try { await PickerWebView.EvaluateJavaScriptAsync($"setLocationPickerTheme({palette})"); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Location picker theme] {ex}"); }
    }

    public async Task StartAsync(bool reset = false)
    {
        if (_locating || (_started && !reset)) return;
        _started = true;
        _locating = true;
        _originLatitude = null;
        _originLongitude = null;
        SetSelection(null, null);
        if (_mapReady)
        {
            try { await PickerWebView.EvaluateJavaScriptAsync("clearLocationPickerOrigin()"); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Location picker reset] {ex}"); }
        }
        RetryLocationButton.IsVisible = false;
        LocationStatusLabel.Text = "Finding your location...";
        try
        {
            var location = await _locationService.GetCurrentLocationAsync();
            if (location is null || !GeoCoordinateHelper.IsMappable(location.Latitude, location.Longitude))
            {
                LocationStatusLabel.Text = "Location unavailable. Retry to place a pin, or post without one.";
                RetryLocationButton.IsVisible = true;
                await ShowUnavailableOnMapAsync();
                return;
            }

            _originLatitude = location.Latitude;
            _originLongitude = location.Longitude;
            SetSelection(location.Latitude, location.Longitude);
            await ShowOriginOnMapAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Location picker] {ex}");
            LocationStatusLabel.Text = "Location permission was denied or the device could not find you. Retry, or post without a pin.";
            RetryLocationButton.IsVisible = true;
            await ShowUnavailableOnMapAsync();
        }
        finally { _locating = false; }
    }

    private void SetSelection(double? latitude, double? longitude, bool refinedPin = false)
    {
        SelectedLatitude = latitude;
        SelectedLongitude = longitude;
        _hasRefinedPin = refinedPin;
        ClearPinButton.IsVisible = refinedPin;
        RestoreLocationButton.IsVisible = _originLatitude.HasValue && !latitude.HasValue;
        if (_originLatitude.HasValue)
            LocationStatusLabel.Text = !latitude.HasValue
                ? "Location removed. This post will not have a map location."
                : refinedPin
                    ? "Refined pin selected within 1 km of your starting location."
                    : "Using your current location. Tap the map to refine it.";
        LocationChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task ShowOriginOnMapAsync()
    {
        if (!_mapReady || !_originLatitude.HasValue || !_originLongitude.HasValue) return;
        var latitude = _originLatitude.Value.ToString("R", CultureInfo.InvariantCulture);
        var longitude = _originLongitude.Value.ToString("R", CultureInfo.InvariantCulture);
        await PickerWebView.EvaluateJavaScriptAsync($"setLocationPickerOrigin({latitude}, {longitude})");
    }

    private async Task ShowUnavailableOnMapAsync()
    {
        if (!_mapReady) return;
        try
        {
            await PickerWebView.EvaluateJavaScriptAsync(
                "setLocationPickerMessage('Location unavailable. Retry or post without a pin.')");
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Location picker unavailable] {ex}"); }
    }

    private async Task ShowSelectionOnMapAsync()
    {
        if (!_mapReady) return;
        if (!_hasRefinedPin || !SelectedLatitude.HasValue || !SelectedLongitude.HasValue)
        {
            await PickerWebView.EvaluateJavaScriptAsync("clearLocationPickerSelection()");
            return;
        }
        var latitude = SelectedLatitude.Value.ToString("R", CultureInfo.InvariantCulture);
        var longitude = SelectedLongitude.Value.ToString("R", CultureInfo.InvariantCulture);
        await PickerWebView.EvaluateJavaScriptAsync($"setLocationPickerSelection({latitude}, {longitude})");
    }

    private async void OnMapNavigated(object sender, WebNavigatedEventArgs e)
    {
        _mapReady = e.Result == WebNavigationResult.Success;
        if (_mapReady)
        {
            try
            {
                await ApplyThemeAsync();
                await ShowOriginOnMapAsync();
                await ShowSelectionOnMapAsync();
                if (!_originLatitude.HasValue && RetryLocationButton.IsVisible)
                    await ShowUnavailableOnMapAsync();
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Location picker map] {ex}"); }
        }
    }

    private async void OnMapNavigating(object sender, WebNavigatingEventArgs e)
    {
        if (!Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) ||
            !uri.Scheme.Equals("communitylocation", StringComparison.OrdinalIgnoreCase)) return;
        e.Cancel = true;
        if (uri.Host != "selected" || !_originLatitude.HasValue || !_originLongitude.HasValue) return;

        var parts = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .Where(part => part.Length == 2)
            .ToDictionary(part => part[0], part => part[1], StringComparer.OrdinalIgnoreCase);
        if (!parts.TryGetValue("latitude", out var latText) ||
            !parts.TryGetValue("longitude", out var lonText) ||
            !double.TryParse(latText, NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude) ||
            !double.TryParse(lonText, NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude) ||
            !GeoCoordinateHelper.IsWithinKilometers(latitude, longitude,
                _originLatitude.Value, _originLongitude.Value, RadiusKilometers)) return;

        SetSelection(latitude, longitude, refinedPin: true);
        try { await ShowSelectionOnMapAsync(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Location picker selection] {ex}"); }
    }

    private async void OnRetryLocationClicked(object sender, EventArgs e) => await StartAsync(true);

    private async void OnClearPinClicked(object sender, EventArgs e)
    {
        SetSelection(_originLatitude, _originLongitude);
        try { await ShowSelectionOnMapAsync(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Location picker reset pin] {ex}"); }
    }

    private async void OnRestoreLocationClicked(object sender, EventArgs e)
    {
        SetSelection(_originLatitude, _originLongitude);
        try { await ShowSelectionOnMapAsync(); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Location picker restore] {ex}"); }
    }
}
