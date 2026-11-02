using CommUnity.Helpers;

namespace CommUnity.Views;

public partial class SettingsPage : ContentPage
{
    public SettingsPage()
    {
        InitializeComponent();
        BindableLayout.SetItemsSource(ThemeSamples, ThemePreviewHelper.Previews);
        DarkModeSwitch.IsToggled = ThemePreviewHelper.IsDarkMode;
        DarkModeSwitch.Toggled += OnDarkModeToggled;
        FirstPinPicker.ItemsSource = NavigationPinService.Destinations.ToList();
        SecondPinPicker.ItemsSource = NavigationPinService.Destinations.ToList();
        FirstPinPicker.ItemDisplayBinding = new Binding(nameof(NavigationDestination.Label));
        SecondPinPicker.ItemDisplayBinding = new Binding(nameof(NavigationDestination.Label));
        FirstPinPicker.SelectedItem = NavigationPinService.FirstPin;
        SecondPinPicker.SelectedItem = NavigationPinService.SecondPin;
        FirstPinPicker.SelectedIndexChanged += OnFirstPinChanged;
        SecondPinPicker.SelectedIndexChanged += OnSecondPinChanged;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        GuestAccountActions.IsVisible = UserSession.IsGuest;
        SignedInAccountActions.IsVisible = !UserSession.IsGuest;
    }

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//LoginPage");
    }

    private void OnDarkModeToggled(object? sender, ToggledEventArgs e)
    {
        ThemePreviewHelper.SetDarkMode(e.Value);
    }

    private void OnThemeClicked(object? sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: Theme theme })
            ThemePreviewHelper.SelectTheme(theme);
    }

    private async void OnSignupClicked(object sender, EventArgs e)
    {
        // Put registration above Login so its back and success actions return there.
        await Shell.Current.GoToAsync("//LoginPage");
        await Shell.Current.GoToAsync("SignupPage");
    }

    private void OnFirstPinChanged(object? sender, EventArgs e)
    {
        if (FirstPinPicker.SelectedItem is NavigationDestination destination)
            NavigationPinService.SetFirstPin(destination);
    }

    private void OnSecondPinChanged(object? sender, EventArgs e)
    {
        if (SecondPinPicker.SelectedItem is NavigationDestination destination)
            NavigationPinService.SetSecondPin(destination);
    }

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Log Out", "Are you sure you want to log out?", "Yes", "No");
        if (confirm)
        {
            UserSession.SignOut();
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
