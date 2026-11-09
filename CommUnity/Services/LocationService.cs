using Microsoft.Maui.Devices.Sensors;

namespace CommUnity.Services;

public class LocationService
{
    // Called only after the person chooses "Use my location".
    public async Task<Location?> GetCurrentLocationAsync()
    {
        var request = new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(15));
        return await Geolocation.Default.GetLocationAsync(request);
    }
}
