using Microsoft.Maui.ApplicationModel;

namespace CommUnity.Views;

public partial class ContactsPage : ContentPage
{
    public ContactsPage()
    {
        InitializeComponent();
        ResourceList.ItemsSource = QuickResourceCatalog.Search(null);
    }

    private void OnSearchIconTapped(object? sender, TappedEventArgs e) =>
        ResourceSearchEntry.Focus();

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
            if (await TryOpenExternalWebsiteAsync(website))
                return;

#if ANDROID
            await DisplayAlert("Chrome unavailable", "Install or enable Google Chrome to open website links.", "OK");
#else
            await DisplayAlert("Website unavailable", "Your device couldn't open this link.", "OK");
#endif
        }
        finally
        {
            button.IsEnabled = true;
        }
    }

#if ANDROID
    private static Task<bool> TryOpenExternalWebsiteAsync(string website)
    {
        using var uri = Android.Net.Uri.Parse(website);
        using var intent = new Android.Content.Intent(Android.Content.Intent.ActionView, uri);
        intent.AddCategory(Android.Content.Intent.CategoryBrowsable);
        intent.AddFlags(Android.Content.ActivityFlags.NewTask);
        intent.SetPackage("com.android.chrome");

        try
        {
            Android.App.Application.Context.StartActivity(intent);
            return Task.FromResult(true);
        }
        catch (Android.Content.ActivityNotFoundException)
        {
            return Task.FromResult(false);
        }
    }
#else
    private static async Task<bool> TryOpenExternalWebsiteAsync(string website)
    {
        try
        {
            return await Browser.Default.OpenAsync(new Uri(website), BrowserLaunchMode.External);
        }
        catch (FeatureNotSupportedException)
        {
            return false;
        }
    }
#endif
}
