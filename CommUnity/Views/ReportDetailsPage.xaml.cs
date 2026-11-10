using CommUnity.Services;

namespace CommUnity.Views;

public partial class ReportDetailsPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public ReportDetailsPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    private async void OnUpdateStatusClicked(object sender, EventArgs e)
    {
        await DisplayAlert("Status Updated", "Report status changed successfully.", "OK");
        await Shell.Current.GoToAsync("..");
    }
}