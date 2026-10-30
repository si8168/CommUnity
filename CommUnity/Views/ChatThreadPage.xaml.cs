using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class ChatThreadPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public ChatThreadPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    private async void OnSendMessageClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(MessageInput.Text)) return;

        var message = new Message
        {
            Content = MessageInput.Text,
            Timestamp = DateTime.UtcNow
        };

        await _databaseService.SaveMessageAsync(message);
        MessageInput.Text = string.Empty;
        await DisplayAlert("Sent", "Message dispatched.", "OK");
    }
}