using Microsoft.Maui.ApplicationModel;

namespace CommUnity.Views;

public partial class ContactsPage : ContentPage
{
    public ContactsPage()
    {
        InitializeComponent();
        ResourceList.ItemsSource = QuickResourceCatalog.Search(null);
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (ResourceList is null)
            return;

        ResourceList.ItemsSource = QuickResourceCatalog.Search(e.NewTextValue);
    }

    private async void OnWebsiteClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: string website } button)
            return;

        button.IsEnabled = false;
        try
        {
            try
            {
                if (await Browser.Default.OpenAsync(new Uri(website), BrowserLaunchMode.External))
                    return;
            }
            catch (FeatureNotSupportedException)
            {
                // Use the in-app viewer when an external browser is unavailable.
            }
#if ANDROID
            catch (Android.Content.ActivityNotFoundException)
            {
                // Some MAUI versions report a missing browser directly.
            }
#endif

            await ShowWebsiteAsync(website);
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

    private Task ShowWebsiteAsync(string website)
    {
        var closeButton = new Button { Text = "Back to contacts", HorizontalOptions = LayoutOptions.Center };
        var status = new Label { Text = "Loading website…", HorizontalTextAlignment = TextAlignment.Center };
        var webView = new WebView();
        webView.Navigating += (_, _) =>
        {
            status.Text = "Loading website…";
            status.IsVisible = true;
        };
        webView.Navigated += (_, args) =>
        {
            status.Text = "Couldn't load this website.";
            status.IsVisible = args.Result != WebNavigationResult.Success;
        };
        webView.Source = new UrlWebViewSource { Url = website };

        var content = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star)
            }
        };
        content.Add(closeButton, 0, 0);
        content.Add(status, 0, 1);
        content.Add(webView, 0, 2);

        var page = new ContentPage { Content = content };
        closeButton.Clicked += async (_, _) =>
        {
            closeButton.IsEnabled = false;
            await page.Navigation.PopModalAsync();
        };
        return Navigation.PushModalAsync(page);
    }
}
