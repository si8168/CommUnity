using CommUnity.Services;

namespace CommUnity.Views;

public partial class MessagesPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private readonly BackgroundDataSyncService _backgroundSync;

    public MessagesPage(DatabaseService databaseService, BackgroundDataSyncService backgroundSync)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _backgroundSync = backgroundSync;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _backgroundSync.DataUpdated += OnBackgroundDataUpdated;
        await LoadMessagesAsync();
    }

    protected override void OnDisappearing()
    {
        _backgroundSync.DataUpdated -= OnBackgroundDataUpdated;
        base.OnDisappearing();
    }

    private void OnBackgroundDataUpdated(BackgroundDataKind kind)
    {
        if (kind != BackgroundDataKind.Messages) return;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Shell.Current?.CurrentPage == this)
                await LoadMessagesAsync();
        });
    }

    private async void OnRefreshClicked(object sender, EventArgs e) =>
        await LoadMessagesAsync(forceRefresh: true);

    private async Task LoadMessagesAsync(bool forceRefresh = false)
    {
        try
        {
            var messages = await _databaseService.GetMessagesAsync(forceRefresh);
            MessagesCollectionView.ItemsSource = messages;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            await DisplayAlert("Can't load messages", "The server isn't responding. Check your connection and try again.", "OK");
        }
    }
}
