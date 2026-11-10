using CommUnity.ViewModels;

namespace CommUnity.Views;

public partial class ReportIssuePage : ContentPage
{
    public ReportIssuePage(ReportIssueViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (BindingContext is ReportIssueViewModel vm)
        {
            await vm.LoadReportsAsync();
        }
    }
}