namespace CommUnity.Views;
using CommUnity.Models;

public partial class CreateCareRequestPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public CreateCareRequestPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    private async void OnSubmitCareRequestClicked(object sender, EventArgs e)
    {
        var careRequest = new CareRequest
        {
            Title = TitleEntry.Text,
            Description = DescriptionEditor.Text,
            Category = CategoryPicker.SelectedItem?.ToString() ?? "General",
            Status = "Pending",
            DateCreated = DateTime.UtcNow
        };

        await _databaseService.SaveCareRequestAsync(careRequest);
        await DisplayAlert("Success", "Care request published to local database!", "OK");
        await Shell.Current.GoToAsync("..");
    }
}