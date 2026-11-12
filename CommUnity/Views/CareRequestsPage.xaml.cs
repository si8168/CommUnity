using CommUnity.Shared.Models;
using CommUnity.Controls;
using CommUnity.Services;
using System.Windows.Input;

namespace CommUnity.Views;

public partial class CareRequestsPage : ContentPage, ITopBarActionPage
{
    private readonly DatabaseService _databaseService;
    private readonly BackgroundDataSyncService _backgroundSync;
    public string TopBarActionText => "New Request";
    public ICommand TopBarActionCommand { get; } = new Command(async () =>
    {
        if (!UserSession.IsGuest)
            await Shell.Current.GoToAsync(nameof(CreateCareRequestPage));
    });

    public CareRequestsPage(DatabaseService databaseService, BackgroundDataSyncService backgroundSync)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _backgroundSync = backgroundSync;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _backgroundSync.DataUpdated += OnBackgroundDataUpdated;
        await TryLoadCareRequests();
    }

    protected override void OnDisappearing()
    {
        _backgroundSync.DataUpdated -= OnBackgroundDataUpdated;
        base.OnDisappearing();
    }

    private void OnBackgroundDataUpdated(BackgroundDataKind kind)
    {
        if (kind != BackgroundDataKind.CareRequests) return;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Shell.Current?.CurrentPage != this) return;
            try { await LoadCareRequests(false); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Care requests view refresh] {ex}"); }
        });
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
