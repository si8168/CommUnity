using CommUnity.Helpers;
using CommUnity.Services;
using CommUnity.Shared.Models;
using System.Runtime.InteropServices;
using System.Security.Claims;

namespace CommUnity.Views;

public partial class CreateCareRequestPage : ContentPage
{
    private readonly DatabaseService _databaseService;
    private bool _isSubmitting;

    public CreateCareRequestPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LocationPicker.StartAsync();
    }

    private void SetSubmittingState(bool isSubmitting)
    {
        _isSubmitting = isSubmitting;

        void ApplyState()
        {
            SubmitButton.IsEnabled = !isSubmitting;
        }

        if (MainThread.IsMainThread)
            ApplyState();
        else
            MainThread.BeginInvokeOnMainThread(ApplyState);
    }

    private async void OnSubmitCareRequestClicked(object sender, EventArgs e)
    {
        if (_isSubmitting)
            return;

        if (string.IsNullOrWhiteSpace(TitleEntry.Text))
        {
            await DisplayAlert("Title required", "Enter a title before submitting your request.", "OK");
            return;
        }

        SetSubmittingState(true);

        try
        {
            var latitude = LocationPicker.SelectedLatitude;
            var longitude = LocationPicker.SelectedLongitude;
            var careRequest = new CareRequest
            {
                Title = TitleEntry.Text.Trim(),
                Description = DescriptionEditor.Text?.Trim() ?? string.Empty,
                Category = CategoryPicker.SelectedItem?.ToString() ?? "General",
                Status = "Open",
                Latitude = latitude,
                Longitude = longitude,
                DateCreated = DateTime.UtcNow
            };

            await _databaseService.SaveCareRequestAsync(careRequest);
            UnityPointsNotificationService.SetPendingPointsReason(
                UserSession.CurrentUser,
                "posting a care request");

            if (UserSession.CurrentUser is not null)
            {
                try
                {
                    string actionKey = $"care:{Guid.NewGuid():N}";
                    var reward = await _databaseService.ApplyRewardAsync(actionKey, true, Guid.NewGuid());
                    UserSession.CurrentUser.PointsBalance = Math.Max(0, reward.PointsBalance);
                    UnityPointsNotificationService.SetBalanceForUser(
                        UserSession.CurrentUser,
                        UserSession.CurrentUser.PointsBalance);

                    int awardedDelta = reward.Delta > 0 ? reward.Delta : (reward.FirstAction ? 5 : 0);
                    if (awardedDelta > 0)
                    {
                        UnityPointsNotificationService.NotifyPointsAwarded(
                            UserSession.CurrentUser,
                            awardedDelta,
                            "posting a care request",
                            "//CareRequests");
                    }
                }
                catch (Exception rewardEx)
                {
                    System.Diagnostics.Debug.WriteLine($"[Care request reward error]: {rewardEx.Message}");
                }
            }

            await DisplayAlert("Request saved",
                latitude.HasValue ? "Your request can now appear on the community map."
                                  : "Your request was saved without a map pin.", "OK");
            await Shell.Current.GoToAsync("..");
        }
        catch (HttpRequestException ex)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[CreateCareRequestPage] HTTP error ({ex.StatusCode}): {ex.Message} | Inner: {ex.InnerException?.Message}");
            var detail = ex.StatusCode.HasValue
                ? $"The server returned {(int)ex.StatusCode.Value} ({ex.StatusCode.Value}) while saving your care request. Please try again."
                : "The server encountered an error while saving your care request. Please try again.";
            await DisplayAlert("Could not save request", detail, "OK");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[CreateCareRequestPage] Unexpected error: {ex}");
            await DisplayAlert(
                "Error",
                "Something went wrong while submitting your request. Please try again.",
                "OK");
        }
        finally
        {
            SetSubmittingState(false);
        }
    }
}
