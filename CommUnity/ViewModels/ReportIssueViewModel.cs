using System.Collections.ObjectModel;
using System.Windows.Input;
using CommUnity.Helpers;
using CommUnity.Services;
using CommUnity.Shared.Models;
using Microsoft.Maui.Graphics.Platform;

namespace CommUnity.ViewModels;

public sealed class RecentReportItem : BindableObject
{
    private ImageSource? _photoSource;
    public int Id { get; }
    public string Title { get; }
    public string Description { get; }
    public string Category { get; }
    public DateTime DateSubmitted { get; }
    public bool HasPhoto => _photoSource is not null;
    public ImageSource? PhotoSource
    {
        get => _photoSource;
        set
        {
            _photoSource = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasPhoto));
        }
    }

    public RecentReportItem(Report report)
    {
        Id = report.Id;
        Title = report.Title;
        Description = report.Description;
        Category = report.Category;
        DateSubmitted = report.DateSubmitted;
    }
}

public class ReportIssueViewModel : BindableObject
{
    public event EventHandler? ReportSubmitted;
    private readonly DatabaseService _databaseService;
    private bool _isLoadingReports;
    private bool _isSubmitting;
    private Task? _reportsLoadTask;
    private string _title = string.Empty;
    private string _description = string.Empty;
    private string _category = string.Empty;
    private string _location = string.Empty;
    private string _latitude = string.Empty;
    private string _longitude = string.Empty;
    private string? _selectedPhotoPath;

    public ObservableCollection<RecentReportItem> Reports { get; } = new();

    public bool IsBusy => _isLoadingReports || _isSubmitting;

    public bool IsNotBusy => !_isSubmitting;

    public string Title
    {
        get => _title;
        set { _title = value; OnPropertyChanged(); }
    }

    public string Description
    {
        get => _description;
        set { _description = value; OnPropertyChanged(); }
    }

    public string Category
    {
        get => _category;
        set { _category = value; OnPropertyChanged(); }
    }

    public string Location
    {
        get => _location;
        set { _location = value; OnPropertyChanged(); }
    }

    public string Latitude
    {
        get => _latitude;
        set { _latitude = value; OnPropertyChanged(); }
    }

    public string Longitude
    {
        get => _longitude;
        set { _longitude = value; OnPropertyChanged(); }
    }

    public string? SelectedPhotoPath
    {
        get => _selectedPhotoPath;
        set
        {
            _selectedPhotoPath = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasPhoto));
        }
    }

    public bool HasPhoto => !string.IsNullOrWhiteSpace(SelectedPhotoPath);

    public ICommand LoadReportsCommand { get; }
    public ICommand SubmitReportCommand { get; }
    public ICommand TakePhotoCommand { get; }

    public ReportIssueViewModel(DatabaseService databaseService)
    {
        _databaseService = databaseService;

        LoadReportsCommand = new Command(async () => await LoadReportsAsync());
        SubmitReportCommand = new Command(async () => await SubmitReportAsync());
        TakePhotoCommand = new Command(async () => await TakePhotoAsync());
    }

    public Task LoadReportsAsync()
    {
        if (_reportsLoadTask is { IsCompleted: false })
            return _reportsLoadTask;

        _reportsLoadTask = LoadReportsCoreAsync();
        return _reportsLoadTask;
    }

    private async Task LoadReportsCoreAsync()
    {
        _isLoadingReports = true;
        OnPropertyChanged(nameof(IsBusy));

        try
        {
            Reports.Clear();
            var reportsList = await _databaseService.GetReportsAsync(requireServerData: true);
            ShowRecentReports(reportsList);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Report list error]: {ex.Message}");
        }
        finally
        {
            _isLoadingReports = false;
            OnPropertyChanged(nameof(IsBusy));
        }
    }

    private void ShowRecentReports(List<Report> reports)
    {
        Reports.Clear();
        foreach (var report in reports.OrderByDescending(report => report.DateSubmitted)
                     .ThenByDescending(report => report.Id).Take(5))
        {
            var item = new RecentReportItem(report);
            Reports.Add(item);
            if (!string.IsNullOrWhiteSpace(report.ImageUrl))
                _ = LoadRecentImageAsync(item);
        }
    }

    private async Task LoadRecentImageAsync(RecentReportItem item)
    {
        var bytes = await _databaseService.GetReportImageAsync(item.Id);
        if (bytes is not null)
            item.PhotoSource = ImageSource.FromStream(() => new MemoryStream(bytes));
    }

    public async Task TakePhotoAsync()
    {
        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            try
            {
                PermissionStatus status = await Permissions.CheckStatusAsync<Permissions.Camera>();
                if (status != PermissionStatus.Granted)
                {
                    status = await Permissions.RequestAsync<Permissions.Camera>();
                }

                if (status != PermissionStatus.Granted)
                {
                    if (Shell.Current != null)
                    {
                        await Shell.Current.DisplayAlert("Permission Denied", "Camera access is required to take photos of issues.", "OK");
                    }
                    return;
                }

                if (MediaPicker.Default.IsCaptureSupported)
                {
                    FileResult? photo = await MediaPicker.Default.CapturePhotoAsync();

                    if (photo != null)
                    {
                        SelectedPhotoPath = await SavePhotoForReportAsync(photo);
                    }
                }
                else
                {
                    if (Shell.Current != null)
                    {
                        await Shell.Current.DisplayAlert("Not Supported", "Camera capture is not supported or no camera app was found.", "OK");
                    }
                }
            }
            catch (Exception ex)
            {
                if (Shell.Current != null)
                {
                    await Shell.Current.DisplayAlert("Camera Error", $"Unable to capture photo: {ex.Message}", "OK");
                }
            }
        });
    }

    private static async Task<string> SavePhotoForReportAsync(FileResult photo)
    {
        var compressedPath = Path.Combine(FileSystem.CacheDirectory, $"report-{Guid.NewGuid():N}.jpg");
        try
        {
            await Task.Run(async () =>
            {
                await using var source = await photo.OpenReadAsync();
                using var image = PlatformImage.FromStream(source)
                    ?? throw new InvalidOperationException("The captured photo could not be decoded.");
                using var scaled = image.Downsize(1600f);
                await using var destination = File.Create(compressedPath);
                await scaled.SaveAsync(destination, ImageFormat.Jpeg, 0.72f);
            });
            return compressedPath;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Photo compression error]: {ex.Message}");
            if (File.Exists(compressedPath)) File.Delete(compressedPath);

            var originalPath = Path.Combine(FileSystem.CacheDirectory,
                $"report-{Guid.NewGuid():N}{Path.GetExtension(photo.FileName)}");
            await using var source = await photo.OpenReadAsync();
            await using var destination = File.Create(originalPath);
            await source.CopyToAsync(destination);
            return originalPath;
        }
    }

    private async Task SubmitReportAsync()
    {
        if (_isSubmitting) return;

        if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Description))
        {
            if (Shell.Current != null)
            {
                await Shell.Current.DisplayAlert("Missing Information", "Please enter both a Title and a Description before submitting.", "OK");
            }
            return;
        }

        if (!GeoCoordinateHelper.TryParse(Latitude, Longitude,
                out var latitude, out var longitude, out var locationError))
        {
            if (Shell.Current != null)
                await Shell.Current.DisplayAlert("Invalid location", locationError, "OK");
            return;
        }

        _isSubmitting = true;
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(IsNotBusy));
        var reportSaved = false;

        try
        {
            string imageBase64Data = string.Empty;
            if (!string.IsNullOrWhiteSpace(SelectedPhotoPath) && File.Exists(SelectedPhotoPath))
            {
                byte[] imageBytes = await File.ReadAllBytesAsync(SelectedPhotoPath);
                var contentType = Path.GetExtension(SelectedPhotoPath).ToLowerInvariant() switch
                {
                    ".png" => "image/png",
                    ".webp" => "image/webp",
                    ".heic" => "image/heic",
                    ".heif" => "image/heif",
                    _ => "image/jpeg"
                };
                imageBase64Data = $"data:{contentType};base64,{Convert.ToBase64String(imageBytes)}";
            }

            var newReport = new Report
            {
                Title = Title.Trim(),
                Description = Description.Trim(),
                Category = string.IsNullOrWhiteSpace(Category) ? "General" : Category.Trim(),
                Location = string.IsNullOrWhiteSpace(Location) ? "Unspecified" : Location.Trim(),
                Latitude = latitude,
                Longitude = longitude,
                ImageUrl = imageBase64Data,
                DateCreated = DateTime.UtcNow
            };

            int savedReportId = await _databaseService.SaveReportAsync(newReport);
            reportSaved = true;

            UnityPointsNotificationService.SetPendingPointsReason(
                UserSession.CurrentUser,
                "posting a report");

            if (UserSession.CurrentUser is not null)
            {
                try
                {
                    string actionKey = savedReportId > 1
                        ? $"report:{savedReportId}"
                        : $"report:{Guid.NewGuid():N}";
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
                            "posting a report",
                            "//Map");
                    }
                }
                catch (Exception rewardEx)
                {
                    System.Diagnostics.Debug.WriteLine($"[Report reward error]: {rewardEx.Message}");
                }
            }

            Title = string.Empty;
            Description = string.Empty;
            Category = string.Empty;
            Location = string.Empty;
            Latitude = string.Empty;
            Longitude = string.Empty;
            SelectedPhotoPath = null;
            ReportSubmitted?.Invoke(this, EventArgs.Empty);

            if (Shell.Current != null)
            {
                await Shell.Current.DisplayAlert("Success",
                    latitude.HasValue
                        ? "Your community report has been submitted and can appear on the map."
                        : "Your community report has been submitted without a map pin.", "OK");
            }
        }
        catch (Exception ex)
        {
            if (Shell.Current != null)
            {
                await Shell.Current.DisplayAlert("Error", $"Submission error: {ex.Message}", "OK");
            }
        }
        finally
        {
            _isSubmitting = false;
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(IsNotBusy));
        }

        if (reportSaved)
        {
            if (_reportsLoadTask is { IsCompleted: false })
                await _reportsLoadTask;
            await LoadReportsAsync();
        }
    }
}