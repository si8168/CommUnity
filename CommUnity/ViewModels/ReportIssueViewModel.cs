using System.Collections.ObjectModel;
using System.Windows.Input;
using CommUnity.Services;
using CommUnity.Shared.Models;

namespace CommUnity.ViewModels;

public class ReportIssueViewModel : BindableObject
{
    private readonly ReportService _reportService;
    private bool _isBusy;
    private string _title = string.Empty;
    private string _description = string.Empty;
    private string _category = string.Empty;
    private string _location = string.Empty;
    private string? _selectedPhotoPath;

    public ObservableCollection<Report> Reports { get; } = new();

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            _isBusy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsNotBusy));
        }
    }

    public bool IsNotBusy => !IsBusy;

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

    public ReportIssueViewModel(ReportService reportService)
    {
        _reportService = reportService;

        LoadReportsCommand = new Command(async () => await LoadReportsAsync());
        SubmitReportCommand = new Command(async () => await SubmitReportAsync());
        TakePhotoCommand = new Command(async () => await TakePhotoAsync());
    }

    public async Task LoadReportsAsync()
    {
        if (IsBusy) return;
        IsBusy = true;

        try
        {
            var reportsList = await _reportService.GetReportsAsync();
            Reports.Clear();
            foreach (var report in reportsList)
            {
                Reports.Add(report);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task TakePhotoAsync()
    {
        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            try
            {
                // 1. Request Runtime Camera Permission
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

                // 2. Open Native Camera
                if (MediaPicker.Default.IsCaptureSupported)
                {
                    FileResult? photo = await MediaPicker.Default.CapturePhotoAsync();

                    if (photo != null)
                    {
                        // Save photo locally so image preview remains accessible
                        string localFilePath = Path.Combine(FileSystem.CacheDirectory, photo.FileName);
                        using (Stream sourceStream = await photo.OpenReadAsync())
                        using (FileStream localFileStream = File.OpenWrite(localFilePath))
                        {
                            await sourceStream.CopyToAsync(localFileStream);
                        }

                        SelectedPhotoPath = localFilePath;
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

    private async Task SubmitReportAsync()
    {
        if (IsBusy) return;

        // 1. Validate required fields with user feedback
        if (string.IsNullOrWhiteSpace(Title) || string.IsNullOrWhiteSpace(Description))
        {
            if (Shell.Current != null)
            {
                await Shell.Current.DisplayAlert("Missing Information", "Please enter both a Title and a Description before submitting.", "OK");
            }
            return;
        }

        IsBusy = true;

        try
        {
            // 2. Convert local photo to Base64 data string for Azure SQL storage
            string imageBase64Data = string.Empty;
            if (!string.IsNullOrWhiteSpace(SelectedPhotoPath) && File.Exists(SelectedPhotoPath))
            {
                byte[] imageBytes = await File.ReadAllBytesAsync(SelectedPhotoPath);
                imageBase64Data = $"data:image/jpeg;base64,{Convert.ToBase64String(imageBytes)}";
            }

            // 3. Build payload
            var newReport = new Report
            {
                Title = Title.Trim(),
                Description = Description.Trim(),
                Category = string.IsNullOrWhiteSpace(Category) ? "General" : Category.Trim(),
                Location = string.IsNullOrWhiteSpace(Location) ? "Unspecified" : Location.Trim(),
                ImageUrl = imageBase64Data,
                DateCreated = DateTime.UtcNow
            };

            // 4. Post to Azure API
            var (success, errorDetails) = await _reportService.CreateReportAsync(newReport);

            if (success)
            {
                Title = string.Empty;
                Description = string.Empty;
                Category = string.Empty;
                Location = string.Empty;
                SelectedPhotoPath = null;

                if (Shell.Current != null)
                {
                    await Shell.Current.DisplayAlert("Success", "Your community report has been submitted!", "OK");
                }

                await LoadReportsAsync();
            }
            else
            {
                if (Shell.Current != null)
                {
                    await Shell.Current.DisplayAlert("Submission Failed", $"Server Response:\n{errorDetails}", "OK");
                }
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
            IsBusy = false;
        }
    }
}