using System.Globalization;

namespace CommUnity.Helpers;

public static class GeoCoordinateHelper
{
    // Empty coordinate fields are allowed; records without coordinates are not pinned.
    public static bool TryParse(string? latitudeText, string? longitudeText,
        out double? latitude, out double? longitude, out string error)
    {
        latitude = null;
        longitude = null;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(latitudeText) && string.IsNullOrWhiteSpace(longitudeText))
            return true;

        if (!double.TryParse(latitudeText?.Trim(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var lat) ||
            !double.TryParse(longitudeText?.Trim(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var lon) ||
            !double.IsFinite(lat) || !double.IsFinite(lon) ||
            lat < -90 || lat > 90 || lon < -180 || lon > 180)
        {
            error = "Enter valid decimal latitude (-90 to 90) and longitude (-180 to 180), using a dot.";
            return false;
        }

        latitude = lat;
        longitude = lon;
        return true;
    }

    public static bool IsMappable(double latitude, double longitude) =>
        double.IsFinite(latitude) && double.IsFinite(longitude) &&
        latitude >= -90 && latitude <= 90 &&
        longitude >= -180 && longitude <= 180 &&
        // Legacy reports with missing coordinates used zero as the default.
        !(latitude == 0 && longitude == 0);

    public static bool IsWithinKilometers(double latitude, double longitude,
        double centerLatitude, double centerLongitude, double radiusKilometers)
    {
        if (!IsMappable(latitude, longitude) || !double.IsFinite(centerLatitude) ||
            !double.IsFinite(centerLongitude) || !double.IsFinite(radiusKilometers) ||
            centerLatitude is < -90 or > 90 || centerLongitude is < -180 or > 180 ||
            radiusKilometers < 0)
            return false;

        const double earthRadiusKilometers = 6371.0088;
        var latitudeDifference = (latitude - centerLatitude) * Math.PI / 180;
        var longitudeDifference = (longitude - centerLongitude) * Math.PI / 180;
        var fromLatitude = centerLatitude * Math.PI / 180;
        var toLatitude = latitude * Math.PI / 180;
        var haversine = Math.Pow(Math.Sin(latitudeDifference / 2), 2) +
            Math.Cos(fromLatitude) * Math.Cos(toLatitude) *
            Math.Pow(Math.Sin(longitudeDifference / 2), 2);
        var distance = 2 * earthRadiusKilometers *
            Math.Asin(Math.Min(1, Math.Sqrt(Math.Max(0, haversine))));
        return distance <= radiusKilometers;
    }
}
