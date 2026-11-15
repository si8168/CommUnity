using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class NotificationsPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private bool _isLoading;

    public NotificationsPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadNotificationsAsync(forceRefresh: true);
    }

    private async Task LoadNotificationsAsync(bool forceRefresh)
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            var notifications = await _databaseService.GetNotificationsAsync(forceRefresh);
            NotificationsList.ItemsSource = notifications;
        }
        catch (Exception)
        {
            await DisplayAlert("Error", "Could not load notifications at this time.", "OK");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private async void OnNotificationSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is AppNotification notification)
        {
            NotificationsList.SelectedItem = null;

            if (!notification.IsRead)
            {
                notification.IsRead = true;
                await _databaseService.MarkNotificationReadAsync(notification.Id);
            }

            if (!string.IsNullOrWhiteSpace(notification.TargetRoute))
            {
                try
                {
                    await Shell.Current.GoToAsync(notification.TargetRoute);
                }
                catch (Exception)
                {
                    // Fallback route handling if needed
                }
            }
        }
    }
}