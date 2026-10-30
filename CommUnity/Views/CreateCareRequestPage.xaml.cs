using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class CreateCareRequestPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public CreateCareRequestPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    private async void OnSubmitClicked(object sender, EventArgs e)
    {
        // Simple validation check
        if (string.IsNullOrWhiteSpace(TitleEntry.Text) || string.IsNullOrWhiteSpace(DescriptionEditor.Text))
        {
            await DisplayAlert("Validation Error", "Please fill in both the title and description.", "OK");
            return;
        }

        // Construct the CareRequest model
        var careRequest = new CareRequest
        {
            Title = TitleEntry.Text,
            Category = CategoryPicker.SelectedItem?.ToString() ?? "General",
            RequesterEmail = EmailEntry.Text ?? string.Empty,
            Description = DescriptionEditor.Text,
            Status = "Open",
            DateCreated = DateTime.UtcNow
        };

        // Save using your DatabaseService
        await _databaseService.SaveCareRequestAsync(careRequest);

        await DisplayAlert("Success", "Your care request has been posted successfully!", "OK");

        // Navigate back to the previous page
        await Shell.Current.GoToAsync("..");
    }
}