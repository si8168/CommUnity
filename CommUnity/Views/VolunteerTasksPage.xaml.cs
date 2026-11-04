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
        try
        {
            var tasks = await _databaseService.GetVolunteerTasksAsync();
            VolunteerTasksCollectionView.ItemsSource = tasks;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            await DisplayAlert("Can't load tasks", "The server isn't responding. Check your connection and try again.", "OK");
        }
    }
}
