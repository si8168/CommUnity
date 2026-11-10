using System.Globalization;
using CommUnity.Services;
using CommUnity.ViewModels;

namespace CommUnity.Views;

public partial class ReportIssuePage : ContentPage
{
    private readonly LocationService _locationService;
    private readonly ReportIssueViewModel _viewModel;

    public ReportIssuePage(ReportIssueViewModel viewModel, LocationService locationService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _locationService = locationService;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadReportsAsync();
    }

    private async void OnUseLocationClicked(object sender, EventArgs e)
    {
        UseLocationButton.IsEnabled = false;
        try
        {
            var location = await _locationService.GetCurrentLocationAsync();
            if (location is null)
            {
                await DisplayAlert("Location unavailable", "Enter coordinates manually, or save without a map pin.", "OK");
                return;
            }
            LatitudeEntry.Text = location.Latitude.ToString("F6", CultureInfo.InvariantCulture);
            LongitudeEntry.Text = location.Longitude.ToString("F6", CultureInfo.InvariantCulture);
        }
        catch (Exception)
        {
            await DisplayAlert("Location unavailable", "Location permission was denied or location is unavailable. You can enter coordinates manually.", "OK");
        }
        finally
        {
            UseLocationButton.IsEnabled = true;
        }
    }
}
