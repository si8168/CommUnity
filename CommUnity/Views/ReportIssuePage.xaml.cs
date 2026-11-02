using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class ReportIssuePage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public ReportIssuePage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    private async void OnTakePhotoClicked(object sender, EventArgs e)
    {
        // Placeholder for Task 2.4 Camera Integration
        await DisplayAlert("Camera", "Camera integration ready for Sprint 2!", "OK");
    }

    private async void OnSubmitReportClicked(object sender, EventArgs e)
    {
        var report = new Report
        {
            Title = TitleEntry.Text,
            Description = DescriptionEditor.Text,
            Category = CategoryPicker.SelectedItem?.ToString() ?? "General",
            Latitude = -36.8485, // Default Auckland placeholder until GPS spike
            Longitude = 174.7633,
            DateSubmitted = DateTime.UtcNow
        };

        await _databaseService.SaveReportAsync(report);
        await DisplayAlert("Success", "Issue reported successfully to local database!", "OK");
        await Shell.Current.GoToAsync("..");
    }
}