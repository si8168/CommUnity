namespace CommUnity.Views;

public partial class MessagesPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public MessagesPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            var messages = await _databaseService.GetMessagesAsync();
            MessagesCollectionView.ItemsSource = messages;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            await DisplayAlert("Can't load messages", "The server isn't responding. Check your connection and try again.", "OK");
        }
    }
}
