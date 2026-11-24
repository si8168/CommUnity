using CommUnity.Services;

namespace CommUnity.Views;

public partial class CreateCareRequestPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    public CreateCareRequestPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LocationPicker.StartAsync();
    }

    private async void OnSubmitCareRequestClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TitleEntry.Text))
        {
            await DisplayAlert("Title required", "Enter a title before submitting your request.", "OK");
            return;
        }
        var latitude = LocationPicker.SelectedLatitude;
        var longitude = LocationPicker.SelectedLongitude;
        var careRequest = new CareRequest
        {
            Title = TitleEntry.Text.Trim(),
            Description = DescriptionEditor.Text?.Trim() ?? string.Empty,
            Category = CategoryPicker.SelectedItem?.ToString() ?? "General",
            Status = "Open",
            Latitude = latitude,
            Longitude = longitude,
            DateCreated = DateTime.UtcNow
        };
        await _databaseService.SaveCareRequestAsync(careRequest);
        await DisplayAlert("Request saved",
            latitude.HasValue ? "Your request can now appear on the community map."
                              : "Your request was saved without a map pin.", "OK");
        await Shell.Current.GoToAsync("..");
    }
}
