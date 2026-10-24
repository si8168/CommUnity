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

    private async void OnDeleteAccountClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Delete Account", "Are you sure you want to delete your account? This action cannot be undone.", "Yes", "No");
        if (confirm)
        {
            // TODO: Implement account deletion logic (clear local DB / reset state)
            await DisplayAlert("Account Deleted", "Your account has been removed.", "OK");
            await Shell.Current.GoToAsync("//LoginPage");
        }
    }
}