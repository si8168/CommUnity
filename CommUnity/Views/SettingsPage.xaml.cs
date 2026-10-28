using CommUnity.Helpers;

namespace CommUnity.Views;

public partial class SettingsPage : ContentPage
{
    private readonly CommUnity.Services.SessionService _session;
    public SettingsPage(CommUnity.Services.SessionService session)
    {
        InitializeComponent();
        _session = session;
        BindableLayout.SetItemsSource(ThemeSamples, ThemePreviewHelper.Previews);
    }

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Log Out", "Are you sure you want to log out?", "Yes", "No");
        if (confirm)
        {
            _session.CurrentUserEmail = null;
            await Shell.Current.GoToAsync(nameof(LoginPage));
        }
    }
}
