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
        var tasks = await _databaseService.GetVolunteerTasksAsync();
        VolunteerTasksCollectionView.ItemsSource = tasks;
    }
}