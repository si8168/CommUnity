using CommUnity.Shared.Models;
using CommUnity.Controls;
using System.Windows.Input;

namespace CommUnity.Views;

public partial class CareRequestsPage : ContentPage, ITopBarActionPage
{
    private readonly DatabaseService _databaseService;
    public string TopBarActionText => "New Request";
    public ICommand TopBarActionCommand { get; } = new Command(async () =>
    {
        if (!UserSession.IsGuest)
            await Shell.Current.GoToAsync(nameof(CreateCareRequestPage));
    });

    public CareRequestsPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadCareRequests();
    }

    private async Task LoadCareRequests()
    {
        // Fetch all care requests from local SQLite database
        var requests = await _databaseService.GetCareRequestsAsync();

        // Bind to the CollectionView (reversing so newest appear first)
        CareRequestsCollection.ItemsSource = requests.OrderByDescending(r => r.DateCreated).ToList();
    }

    private async void OnRefreshing(object sender, EventArgs e)
    {
        RefreshView.IsRefreshing = true;
        await LoadCareRequests();
        RefreshView.IsRefreshing = false;
    }

}
