using System.Globalization;
using CommUnity.Helpers;
using CommUnity.Services;
using CommUnity.ViewModels;

namespace CommUnity.Views;

public partial class ReportIssuePage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly LocationService _locationService;

    public ReportIssuePage(DatabaseService databaseService, LocationService locationService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _locationService = locationService;
    }

    private async void OnUseLocationClicked(object sender, EventArgs e)
    {
        try
        {
            var location = await _locationService.GetCurrentLocationAsync();
            if (location is null)
            {
                await DisplayAlert("Location unavailable", "Enter coordinates manually, or save without a map pin.", "OK");
                return;
            }
            LatitudeEntry.Text = location.Latitude.ToString("F6", CultureInfo.InvariantCulture);
            LongitudeEntry.Text = location.Longitude.ToString("F6", CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            await DisplayAlert("Location unavailable", "Location permission was denied or location is unavailable. You can enter coordinates manually.", "OK");
        }
    }

    private async void OnSubmitReportClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TitleEntry.Text))
        {
            await DisplayAlert("Title required", "Enter a title before submitting the report.", "OK");
            return;
        }
        if (!GeoCoordinateHelper.TryParse(LatitudeEntry.Text, LongitudeEntry.Text,
                out var latitude, out var longitude, out var error))
        {
            await DisplayAlert("Invalid location", error, "OK");
            return;
        }

        var report = new Report
        {
            Title = TitleEntry.Text.Trim(),
            Description = DescriptionEditor.Text?.Trim() ?? string.Empty,
            Category = CategoryPicker.SelectedItem?.ToString() ?? "General",
            Latitude = latitude ?? 0,  // 0,0 is the existing Report model's unlocated sentinel.
            Longitude = longitude ?? 0,
            DateSubmitted = DateTime.UtcNow
        };
        await _databaseService.SaveReportAsync(report);
        await DisplayAlert("Report saved",
            latitude.HasValue ? "Your report can now appear on the community map."
                              : "Your report was saved without a location and will not be shown on the map.", "OK");
        await Shell.Current.GoToAsync("..");
    }
}
