using CommUnity.Services;
using CommUnity.Shared.Models;
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;

namespace CommUnity.Views;

public partial class MapPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly ReportService _reportService;

    public MapPage(DatabaseService databaseService, ReportService reportService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _reportService = reportService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadReportPinsAsync();
    }

    private async Task LoadReportPinsAsync()
    {
        try
        {
            var reports = await _reportService.GetReportsAsync();

#if !WINDOWS
            if (CommunityMap == null) return;

            CommunityMap.Pins.Clear();

            // Default map center location (Auckland region fallback)
            Location centerLocation = new Location(-36.848461, 174.763336);

            foreach (var report in reports)
            {
                Location pinLocation = (report.Latitude != 0 && report.Longitude != 0)
                    ? new Location(report.Latitude, report.Longitude)
                    : centerLocation;

                var pin = new Pin
                {
                    Label = $"[{report.Category.ToUpper()}] {report.Title}",
                    Address = string.IsNullOrWhiteSpace(report.Location) ? "Community Area" : report.Location,
                    Type = GetPinTypeForCategory(report.Category),
                    Location = pinLocation
                };

                pin.MarkerClicked += async (s, args) =>
                {
                    var navParams = new Dictionary<string, object> { { "Report", report } };
                    await Shell.Current.GoToAsync(nameof(ReportDetailsPage), navParams);
                };

                CommunityMap.Pins.Add(pin);
            }

            CommunityMap.MoveToRegion(MapSpan.FromCenterAndRadius(centerLocation, Distance.FromKilometers(5)));
#endif
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Map Load Error]: {ex.Message}");
        }
    }

    private PinType GetPinTypeForCategory(string category)
    {
        return category.ToLower() switch
        {
            "safety" or "warning" => PinType.SearchResult,
            "maintenance" => PinType.SavedPin,
            "food" => PinType.Place,
            "care" or "babysitting" => PinType.Place,
            _ => PinType.Generic
        };
    }
}