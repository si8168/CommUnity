namespace CommUnity.Views;

public partial class CareRequestsPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public CareRequestsPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var requests = await _databaseService.GetCareRequestsAsync();
        CareRequestsCollectionView.ItemsSource = requests;
    }
}