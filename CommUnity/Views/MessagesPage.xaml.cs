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
        var messages = await _databaseService.GetMessagesAsync();
        MessagesCollectionView.ItemsSource = messages;
    }
}