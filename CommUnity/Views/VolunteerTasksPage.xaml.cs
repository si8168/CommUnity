namespace CommUnity.Views;

public partial class VolunteerTasksPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public VolunteerTasksPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        VolunteerTasksCollectionView.ItemsSource = await _databaseService.GetVolunteerTasksAsync();
    }

    private async void OnViewDetailsClicked(object sender, EventArgs e)
    {
        if (sender is Button button && button.CommandParameter is int taskId)
        {
            await Shell.Current.GoToAsync(nameof(TaskDetailsPage),
                new Dictionary<string, object> { ["TaskId"] = taskId });
        }
    }
}
