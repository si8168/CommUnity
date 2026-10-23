using CommUnity.Helpers;

namespace CommUnity.Views;

public partial class SettingsPage : ContentPage
{
    public SettingsPage()
    {
        InitializeComponent();
        BindableLayout.SetItemsSource(ThemeSamples, ThemePreviewHelper.Previews);
        FirstPinPicker.ItemsSource = NavigationPinService.Destinations.ToList();
        SecondPinPicker.ItemsSource = NavigationPinService.Destinations.ToList();
        FirstPinPicker.ItemDisplayBinding = new Binding(nameof(NavigationDestination.Label));
        SecondPinPicker.ItemDisplayBinding = new Binding(nameof(NavigationDestination.Label));
        FirstPinPicker.SelectedItem = NavigationPinService.FirstPin;
        SecondPinPicker.SelectedItem = NavigationPinService.SecondPin;
        FirstPinPicker.SelectedIndexChanged += OnFirstPinChanged;
        SecondPinPicker.SelectedIndexChanged += OnSecondPinChanged;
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
            await Shell.Current.GoToAsync("//LoginPage");
        }
    }

    private async void OnDeleteAccountClicked(object sender, EventArgs e)
    {
        bool confirm = await DisplayAlert("Delete Account", "Are you sure you want to delete your account? This action cannot be undone.", "Yes", "No");
        if (confirm)
        {
            throw new InvalidOperationException("Not implemented.");
        }
    }
}
