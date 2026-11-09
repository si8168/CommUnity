namespace CommUnity.Views
{
    public partial class MainPage : ContentPage
    {

        public MainPage()
        {
            InitializeComponent();
        }

        private async void OnVolunteerTasksClicked(object sender, EventArgs e) =>
            await Shell.Current.GoToAsync(nameof(VolunteerTasksPage));

        private async void OnReportsClicked(object sender, EventArgs e) =>
            await Shell.Current.GoToAsync(nameof(ReportsPage));

        private async void OnCareRequestsClicked(object sender, EventArgs e) =>
            await Shell.Current.GoToAsync(nameof(CareRequestsPage));
    }
}
