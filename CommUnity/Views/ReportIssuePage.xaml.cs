using System.Globalization;
using CommUnity.Helpers;
using CommUnity.Services;
using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class ReportIssuePage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly LocationService _locationService;
    private string? _capturedPhotoPath;

    public ReportIssuePage(DatabaseService databaseService, LocationService locationService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _locationService = locationService;
    }

    private async void OnTakePhotoClicked(object sender, EventArgs e)
    {
        try
        {
            if (MediaPicker.Default.IsCaptureSupported)
            {
                FileResult photo = await MediaPicker.Default.CapturePhotoAsync();
                if (photo != null)
                {
                    string localFilePath = Path.Combine(FileSystem.CacheDirectory, photo.FileName);
                    using Stream sourceStream = await photo.OpenReadAsync();
                    using FileStream localStream = File.OpenWrite(localFilePath);
                    await sourceStream.CopyToAsync(localStream);

                    _capturedPhotoPath = localFilePath;
                    PhotoPreview.Source = ImageSource.FromFile(localFilePath);
                    PhotoPreview.IsVisible = true;
                }
            }
            else
            {
                await DisplayAlert("Camera unavailable", "Camera capture is not supported on this device.", "OK");
            }
        }
        catch (PermissionException)
        {
            await DisplayAlert("Permission denied", "Camera permissions are required to take photos.", "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Camera error", $"Could not capture photo: {ex.Message}", "OK");
        }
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
            await DisplayAlert("Location unavailable", "Location permission was denied or unavailable.", "OK");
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

        double lat = latitude ?? 0;
        double lng = longitude ?? 0;

        var report = new Report
        {
            Title = TitleEntry.Text.Trim(),
            Description = DescriptionEditor.Text?.Trim() ?? string.Empty,
            Category = CategoryPicker.SelectedItem?.ToString() ?? "General",
            Status = "Active",
            Location = (lat != 0 || lng != 0) ? $"{lat:F5}, {lng:F5}" : "Community Area",
            ImageUrl = _capturedPhotoPath,
            Latitude = lat,
            Longitude = lng,
            DateSubmitted = DateTime.UtcNow
        };

        try
        {
            await _databaseService.SaveReportAsync(report);
            await DisplayAlert("Report saved", "Your issue report has been successfully created.", "OK");
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Save failed", $"Server rejected the report: {ex.Message}", "OK");
        }
    }
}