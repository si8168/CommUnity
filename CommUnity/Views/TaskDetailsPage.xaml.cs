namespace CommUnity.Views;

public partial class TaskDetailsPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public TaskDetailsPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    private async void OnClaimTaskClicked(object sender, EventArgs e)
    {
        await DisplayAlert("Claimed", "You have successfully signed up for this task!", "OK");
        await Shell.Current.GoToAsync("..");
    }
}