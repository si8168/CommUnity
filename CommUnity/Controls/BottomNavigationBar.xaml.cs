namespace CommUnity.Controls;

public partial class BottomNavigationBar : ContentView
{
    public BottomNavigationBar()
    {
        InitializeComponent();
    }

    private async void OnHomeClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//MainPage");

    private async void OnMapClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//Map");

    private async void OnReportClicked(object sender, EventArgs e)
    {
        if (Shell.Current.CurrentPage is not Views.ReportIssuePage)
            await Shell.Current.GoToAsync(nameof(Views.ReportIssuePage));
    }

    private async void OnMessagesClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//Messages");

    private async void OnSettingsClicked(object sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//Settings");
}
