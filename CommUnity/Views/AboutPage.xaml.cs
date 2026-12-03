using Microsoft.Maui.ApplicationModel;

namespace CommUnity.Views;

public partial class AboutPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public AboutPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;

        var migrations = ClientDatabaseMigration.Ids.Split('|', StringSplitOptions.RemoveEmptyEntries);
        ClientVersionLabel.Text = $"Client Version: {migrations.Length}";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        ServerVersionLabel.Text = "Server Version: Checking...";

        try
        {
            var version = await _databaseService.GetServerVersionAsync();
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                ServerVersionLabel.Text = $"Server Version: {version ?? "Unavailable"}";
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AboutPage server version check failed]: {ex.Message}");
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                ServerVersionLabel.Text = "Server Version: Unavailable";
            });
        }
    }
}