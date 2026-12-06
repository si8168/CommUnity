using Microsoft.Maui.Devices.Sensors;
using Microsoft.Maui.ApplicationModel;

namespace CommUnity.Services;

public class LocationService
{
    private static readonly TimeSpan CacheLocationMaxAge = TimeSpan.FromHours(1);
    private Location? _lastRequestedLocation;
    private DateTimeOffset _lastRequestedAt;

    // Called when a creation form opens or the person explicitly requests their location.
    public async Task<Location?> GetCurrentLocationAsync()
    {
        var request = new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(15));
        var location = await Geolocation.Default.GetLocationAsync(request);
        if (location is not null)
        {
            _lastRequestedLocation = location;
            _lastRequestedAt = DateTimeOffset.UtcNow;
        }
        return location;
    }

    // Never requests permission or a fresh GPS fix during normal report loading.
    public async Task<Location?> GetRecentLocationForCacheAsync()
    {
        try
        {
            if (await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
                return null;
            var location = await Geolocation.Default.GetLastKnownLocationAsync();
            if (location is not null &&
                DateTimeOffset.UtcNow - location.Timestamp <= CacheLocationMaxAge &&
                location.Timestamp >= _lastRequestedAt)
                return location;
            return _lastRequestedLocation is not null &&
                DateTimeOffset.UtcNow - _lastRequestedAt <= CacheLocationMaxAge
                ? _lastRequestedLocation : null;
        }
        catch
        {
            return null;
        }
    }
}
