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
        await TryLoadCareRequests();
    }

    private async Task TryLoadCareRequests(bool forceRefresh = false)
    {
        try
        {
            await LoadCareRequests(forceRefresh);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            await DisplayAlert("Can't load requests", "The server isn't responding. Check your connection and try again.", "OK");
        }
    }

    private async Task LoadCareRequests(bool forceRefresh)
    {
        // Fetch care requests from the server.
        var requests = await _databaseService.GetCareRequestsAsync(forceRefresh);

        // Bind to the CollectionView (reversing so newest appear first)
        CareRequestsCollection.ItemsSource = requests.OrderByDescending(r => r.DateCreated).ToList();
    }

    private async void OnRefreshing(object sender, EventArgs e)
    {
        try
        {
            await TryLoadCareRequests(true);
        }
        finally
        {
            RefreshView.IsRefreshing = false;
        }
    }

}
