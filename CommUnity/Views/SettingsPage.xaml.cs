using CommUnity.Helpers;

namespace CommUnity.Views;

public partial class SettingsPage : ContentPage
{
    public SettingsPage()
    {
        InitializeComponent();
        BindableLayout.SetItemsSource(ThemeSamples, ThemePreviewHelper.Previews);
    }

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Log Out", "Are you sure you want to log out?", "Yes", "No");
        if (confirm)
        {
            await Shell.Current.GoToAsync("//LoginPage");
        }
    }
}
