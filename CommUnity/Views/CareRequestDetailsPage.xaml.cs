using System.Collections.ObjectModel;
using System.Globalization;
using CommUnity.Services;
using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class CareRequestDetailsPage : ContentPage, IQueryAttributable
{
    private readonly DatabaseService _databaseService;
    private readonly SessionService _session;
    private int _requestId;
    private CareRequest? _request;
    public ObservableCollection<CareRequestComment> Comments { get; } = new();

    public CareRequestDetailsPage(DatabaseService databaseService, SessionService session)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _session = session;
        BindingContext = this;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("CareRequestId", out var value) &&
            int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out var id))
            _requestId = id;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadRequestAsync();
    }

    private async Task LoadRequestAsync()
    {
        DeleteRequestButton.IsVisible = false;
        if (_requestId <= 0)
        {
            TitleLabel.Text = "No request selected";
            PostCommentButton.IsEnabled = false;
            return;
        }

        try
        {
            _request = await _databaseService.GetCareRequestAsync(_requestId);
            if (_request is null) throw new InvalidOperationException("Request not found.");

            TitleLabel.Text = _request.Title;
            CategoryLabel.Text = _request.Category;
            DescriptionLabel.Text = _request.Description;
            OwnerLabel.Text = $"Requested by {_request.RequesterName}";
            DateLabel.Text = _request.DateCreated.ToLocalTime().ToString("dd MMM yyyy, h:mm tt");
            StatusLabel.Text = $"Status: {_request.Status}";
            OwnerControls.IsVisible = !string.IsNullOrWhiteSpace(_session.CurrentUserEmail) &&
                string.Equals(_request.RequesterEmail, _session.CurrentUserEmail,
                StringComparison.OrdinalIgnoreCase);
            DeleteRequestButton.IsVisible = UserSession.IsAdmin ||
                (!string.IsNullOrWhiteSpace(_session.CurrentUserEmail) && OwnerControls.IsVisible);
            StatusPicker.SelectedItem = _request.Status;
            PostCommentButton.IsEnabled = !string.IsNullOrWhiteSpace(_session.CurrentUserEmail);
            CommentEditor.IsEnabled = PostCommentButton.IsEnabled;
            await LoadCommentsAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            TitleLabel.Text = "Request unavailable";
            DescriptionLabel.Text = "This request could not be loaded. Please try again later.";
            OwnerControls.IsVisible = false;
            PostCommentButton.IsEnabled = false;
        }
    }

    private async Task LoadCommentsAsync()
    {
        var comments = await _databaseService.GetCareRequestCommentsAsync(_requestId);
        Comments.Clear();
        foreach (var comment in comments) Comments.Add(comment);
        EmptyCommentsLabel.IsVisible = Comments.Count == 0;
        CommentsHeading.Text = $"Conversation · {Comments.Count}";
    }

    private async void OnPostCommentClicked(object sender, EventArgs e)
    {
        var body = CommentEditor.Text?.Trim();
        if (string.IsNullOrEmpty(body))
        {
            await DisplayAlert("Comment required", "Write a comment before posting.", "OK");
            return;
        }
        PostCommentButton.IsEnabled = false;
        try
        {
            await _databaseService.AddCareRequestCommentAsync(_requestId, body);
            CommentEditor.Text = string.Empty;
            await LoadCommentsAsync();
        }
        catch (Exception)
        {
            await DisplayAlert("Comment not posted", "Please try again.", "OK");
        }
        finally { PostCommentButton.IsEnabled = true; }
    }

    private async void OnSaveStatusClicked(object sender, EventArgs e)
    {
        if (_request is null || !OwnerControls.IsVisible || StatusPicker.SelectedItem is not string status) return;
        SaveStatusButton.IsEnabled = false;
        try
        {
            await _databaseService.SetCareRequestStatusAsync(_requestId, status);
            _request.Status = status;
            StatusLabel.Text = $"Status: {status}";
            await DisplayAlert("Status updated", "Your request status is now visible to the community.", "OK");
        }
        catch (Exception)
        {
            await DisplayAlert("Status not saved", "Please try again.", "OK");
        }
        finally { SaveStatusButton.IsEnabled = true; }
    }

    private async void OnDeleteRequestClicked(object sender, EventArgs e)
    {
        if (_request is null || !DeleteRequestButton.IsVisible) return;
        if (!await DisplayAlert("Delete request?", "Permanently delete this care request and its comments?",
                "Delete", "Cancel")) return;

        DeleteRequestButton.IsEnabled = false;
        try
        {
            await _databaseService.DeleteCareRequestAsync(_request.Id);
            await Shell.Current.GoToAsync("..");
        }
        catch (Exception)
        {
            await DisplayAlert("Request not deleted", "Could not delete this request. Please try again.", "OK");
            DeleteRequestButton.IsEnabled = true;
        }
    }
}
