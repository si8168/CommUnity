namespace CommUnity.Views;

public partial class AboutPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public AboutPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        ClientVersionLabel.Text = $"Client Version: {AppInfo.Current.VersionString}";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        ServerVersionLabel.Text = "Server Version: Checking...";
        var version = await _databaseService.GetServerVersionAsync();
        ServerVersionLabel.Text = $"Server Version: {version ?? "Unavailable"}";
    }
}
