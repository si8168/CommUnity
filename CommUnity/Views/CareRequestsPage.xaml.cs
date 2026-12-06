using CommUnity.Shared.Models;
using CommUnity.Controls;
using CommUnity.Services;
using System.Windows.Input;

namespace CommUnity.Views;

public partial class CareRequestsPage : ContentPage, ITopBarActionPage
{
    private const int PageSize = 10;
    private readonly DatabaseService _databaseService;
    private readonly BackgroundDataSyncService _backgroundSync;
    private List<CareRequest> _requests = new();
    private int _pageIndex;

    public string TopBarActionText => "New Request";
    public ICommand TopBarActionCommand { get; } = new Command(async () =>
    {
        if (!UserSession.IsGuest)
            await Shell.Current.GoToAsync(nameof(CreateCareRequestPage));
    });

    public CareRequestsPage(DatabaseService databaseService, BackgroundDataSyncService backgroundSync)
    {
        InitializeComponent();
        _databaseService = databaseService;
        _backgroundSync = backgroundSync;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _backgroundSync.DataUpdated += OnBackgroundDataUpdated;
        await TryLoadCareRequests();
    }

    protected override void OnDisappearing()
    {
        _backgroundSync.DataUpdated -= OnBackgroundDataUpdated;
        base.OnDisappearing();
    }

    private void OnBackgroundDataUpdated(BackgroundDataKind kind)
    {
        if (kind != BackgroundDataKind.CareRequests) return;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (Shell.Current?.CurrentPage != this) return;
            try { await LoadCareRequests(false); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[Care requests view refresh] {ex}"); }
        });
    }

    private async Task TryLoadCareRequests(bool forceRefresh = false)
    {
        try { await LoadCareRequests(forceRefresh); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            await DisplayAlert("Can't load requests", "The server isn't responding. Check your connection and try again.", "OK");
        }
    }

    private async Task LoadCareRequests(bool forceRefresh)
    {
        _requests = await _databaseService.GetCareRequestsAsync(forceRefresh);
        ApplySearchAndPage();
    }

    private void ApplySearchAndPage()
    {
        var query = RequestSearchBar.Text?.Trim() ?? string.Empty;
        var filtered = _requests.Where(request => string.IsNullOrEmpty(query) ||
                request.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                request.Description.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                request.Category.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                request.RequesterName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                request.Status.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(request => request.DateCreated).ThenByDescending(request => request.Id).ToList();

        var pageCount = Math.Max(1, (filtered.Count + PageSize - 1) / PageSize);
        _pageIndex = Math.Clamp(_pageIndex, 0, pageCount - 1);
        CareRequestsCollection.ItemsSource = filtered.Skip(_pageIndex * PageSize).Take(PageSize).ToList();
        ResultsLabel.Text = $"{filtered.Count} request{(filtered.Count == 1 ? "" : "s")} to explore";
        PageLabel.Text = $"Page {_pageIndex + 1} of {pageCount}";
        PreviousButton.IsEnabled = _pageIndex > 0;
        NextButton.IsEnabled = _pageIndex + 1 < pageCount;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        _pageIndex = 0;
        ApplySearchAndPage();
    }

    private void OnPreviousClicked(object sender, EventArgs e)
    {
        _pageIndex--;
        ApplySearchAndPage();
    }

    private void OnNextClicked(object sender, EventArgs e)
    {
        _pageIndex++;
        ApplySearchAndPage();
    }

    private async void OnRequestTapped(object sender, TappedEventArgs e)
    {
        if (e.Parameter is int id)
            await Shell.Current.GoToAsync(nameof(CareRequestDetailsPage),
                new Dictionary<string, object> { ["CareRequestId"] = id });
    }

    private async void OnRefreshing(object sender, EventArgs e)
    {
        try { await TryLoadCareRequests(true); }
        finally { RefreshView.IsRefreshing = false; }
    }
}
