namespace CommUnity.Views;

public partial class ContactsPage : ContentPage
{
    public ContactsPage()
    {
        InitializeComponent();
        ResourceList.ItemsSource = QuickResourceCatalog.Entries;
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (ResourceList is null)
            return;

        ResourceList.ItemsSource = QuickResourceCatalog.Search(e.NewTextValue);
    }

    private async void OnWebsiteClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: string website })
            return;

        if (!await Microsoft.Maui.ApplicationModel.Launcher.Default.TryOpenAsync(new Uri(website)))
            await DisplayAlert("Website unavailable", "Your device couldn't open this link.", "OK");
    }
}
