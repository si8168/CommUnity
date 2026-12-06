using CommUnity.Helpers;
using CommUnity.Services;
using CommUnity.Shared.Models;
using Microsoft.Maui.Storage;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace CommUnity.Views;

public partial class NotificationsPage : ContentPage
{
    private const string LocalForegroundPushKeyPrefix = "CommUnity_ForegroundPushes_v1";

    private static readonly string[] UserScopePreferenceKeys =
    [
        "CurrentUserId",
        "UserId",
        "ActiveUserId",
        "CurrentUserEmail",
        "UserEmail"
    ];

    private readonly DatabaseService _databaseService;
    private readonly List<NotificationDisplayItem> _allItems = [];
    private string _activeFilter = "ALL";
    private bool _isLoading;

    public ObservableCollection<NotificationDisplayItem> FilteredNotifications { get; } = [];

    public NotificationsPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        NotificationsList.ItemsSource = FilteredNotifications;
        UpdateFilterButtonStyles();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadNotificationsAsync(forceRefresh: true);
    }

    private async void OnRefreshing(object sender, EventArgs e)
    {
        await LoadNotificationsAsync(forceRefresh: true);
        NotificationsRefreshView.IsRefreshing = false;
    }

    private async Task LoadNotificationsAsync(bool forceRefresh)
    {
        if (_isLoading) return;
        _isLoading = true;

        try
        {
            var serverNotifications = await _databaseService.GetNotificationsAsync(forceRefresh);

            _allItems.Clear();
            foreach (var n in serverNotifications.OrderByDescending(x => x.Timestamp))
            {
                _allItems.Add(new NotificationDisplayItem(n));
            }

            foreach (var local in LoadLocalForegroundPushes())
            {
                bool alreadyOnServer = _allItems.Any(s =>
                    s.DisplayTitle.Contains(StripChannelPrefix(local.Title), StringComparison.OrdinalIgnoreCase) &&
                    Math.Abs((s.TimestampUtc - local.Timestamp).TotalMinutes) < 5);

                if (!alreadyOnServer)
                {
                    _allItems.Insert(0, new NotificationDisplayItem(local));
                }
            }

            System.Diagnostics.Debug.WriteLine(
                $"[NotificationsPage] Server={serverNotifications.Count}, TotalDisplayed={_allItems.Count}, Scope={GetCurrentUserScope()}");

            ApplyFilterAndSummary();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[NotificationsPage ERROR]: {ex}");
            await DisplayAlert("Error", "Could not load notifications at this time.", "OK");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void ApplyFilterAndSummary()
    {
        FilteredNotifications.Clear();

        IEnumerable<NotificationDisplayItem> query = _activeFilter switch
        {
            "UNREAD" => _allItems.Where(i => i.IsUnread),
            "PUSH" => _allItems.Where(i => !i.IsEmail),
            "EMAIL" => _allItems.Where(i => i.IsEmail),
            _ => _allItems
        };

        foreach (var item in query)
        {
            FilteredNotifications.Add(item);
        }

        int unreadCount = _allItems.Count(i => i.IsUnread);
        int readCount = _allItems.Count(i => i.IsRead);

        UnreadSummaryLabel.Text = unreadCount == 0
            ? $"All caught up ({_allItems.Count} total)"
            : $"{unreadCount} unread • {_allItems.Count} total";

        MarkAllReadButton.IsEnabled = unreadCount > 0;
        ClearReadButton.IsEnabled = readCount > 0;
    }

    private async void OnFilterClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: string filter })
        {
            _activeFilter = filter;
            UpdateFilterButtonStyles();
            ApplyFilterAndSummary();

            if (filter == "PUSH")
            {
                await ShowPushLogDialogAsync();
            }
        }
    }

    private async void OnViewPushLogClicked(object sender, EventArgs e)
    {
        await ShowPushLogDialogAsync();
    }

    private async Task ShowPushLogDialogAsync()
    {
        var logs = await NotificationRegistrationService.ReadDiagnosticLogsAsync(30);
        bool copy = await DisplayAlert("Push Diagnostic Log", logs, "Copy Log", "Close");
        if (copy)
        {
            await Clipboard.Default.SetTextAsync(logs);
        }
    }

    private void UpdateFilterButtonStyles()
    {
        var activeBg = ResolveThemeColor("ThemeAccentColor", Color.FromArgb("#9880E5"));
        var inactiveBg = ResolveThemeColor("ThemeSurfaceColor", Color.FromArgb("#F8FAFC"));
        var inactiveFg = ResolveThemeColor("ThemeTextColor", Color.FromArgb("#172B54"));

        (Button Btn, string Key)[] map =
        [
            (FilterAllBtn, "ALL"),
            (FilterUnreadBtn, "UNREAD"),
            (FilterPushBtn, "PUSH"),
            (FilterEmailBtn, "EMAIL")
        ];

        foreach (var (btn, key) in map)
        {
            bool active = _activeFilter == key;
            btn.BackgroundColor = active ? activeBg : inactiveBg;
            btn.TextColor = active ? Colors.White : inactiveFg;
            btn.FontAttributes = active ? FontAttributes.Bold : FontAttributes.None;
        }
    }

    private static Color ResolveThemeColor(string key, Color fallback) =>
        Application.Current?.Resources.TryGetValue(key, out var val) == true && val is Color c
            ? c
            : fallback;

    private async void OnMarkAllReadClicked(object sender, EventArgs e)
    {
        foreach (var item in _allItems.Where(i => i.IsUnread))
        {
            item.IsRead = true;
        }

        MarkAllLocalForegroundPushesRead();
        ApplyFilterAndSummary();
        await _databaseService.MarkAllNotificationsReadAsync();
    }

    private void OnDeleteNotificationInvoked(object sender, EventArgs e)
    {
        if (sender is not SwipeItem { CommandParameter: NotificationDisplayItem item })
            return;

        DeleteNotification(item);
    }

    private async void OnClearReadClicked(object sender, EventArgs e)
    {
        var readItems = _allItems.Where(i => i.IsRead).ToList();
        if (readItems.Count == 0)
            return;

        bool confirm = await DisplayAlert(
            "Clear Read Notifications",
            $"Remove {readItems.Count} read notification(s)?",
            "Clear",
            "Cancel");

        if (!confirm)
            return;

        foreach (var item in readItems)
        {
            _allItems.Remove(item);
            RemoveLocalForegroundPush(item);
        }

        ApplyFilterAndSummary();
    }

    private void DeleteNotification(NotificationDisplayItem item)
    {
        _allItems.Remove(item);
        RemoveLocalForegroundPush(item);
        ApplyFilterAndSummary();
    }

    private static string GetCurrentUserScope()
    {
        var currentUser = UserSession.CurrentUser;
        if (currentUser is not null)
        {
            if (currentUser.Id > 0)
                return $"id_{currentUser.Id}";
            if (!string.IsNullOrWhiteSpace(currentUser.Username))
                return $"user_{currentUser.Username.Trim().ToLowerInvariant()}";
            if (!string.IsNullOrWhiteSpace(currentUser.Email))
                return currentUser.Email.Trim().ToLowerInvariant();
        }

        foreach (var key in UserScopePreferenceKeys)
        {
            var value = Preferences.Default.Get(key, string.Empty);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim().ToLowerInvariant();
            }
        }

        return "default";
    }

    private static string GetScopedForegroundPushKey() =>
        $"{LocalForegroundPushKeyPrefix}_{GetCurrentUserScope()}";

    private static string StripChannelPrefix(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return string.Empty;

        return title.StartsWith("🔔 ", StringComparison.Ordinal) || title.StartsWith("✉️ ", StringComparison.Ordinal)
            ? title[2..].TrimStart()
            : title;
    }

    private static void RemoveLocalForegroundPush(NotificationDisplayItem item)
    {
        var list = LoadLocalForegroundPushes();
        if (list.Count == 0)
            return;

        int removed = list.RemoveAll(local =>
            string.Equals(StripChannelPrefix(local.Title), item.DisplayTitle, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(local.Description, item.Description, StringComparison.Ordinal) &&
            Math.Abs((local.Timestamp - item.TimestampUtc).TotalMinutes) < 5);

        if (removed > 0)
        {
            Preferences.Default.Set(GetScopedForegroundPushKey(), JsonSerializer.Serialize(list));
        }
    }

    private static void MarkLocalForegroundPushRead(NotificationDisplayItem item)
    {
        var list = LoadLocalForegroundPushes();
        var local = list.FirstOrDefault(candidate =>
            string.Equals(StripChannelPrefix(candidate.Title), item.DisplayTitle, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(candidate.Description, item.Description, StringComparison.Ordinal) &&
            Math.Abs((candidate.Timestamp - item.TimestampUtc).TotalMinutes) < 5);
        if (local is null) return;

        local.IsRead = true;
        Preferences.Default.Set(GetScopedForegroundPushKey(), JsonSerializer.Serialize(list));
    }

    private static void MarkAllLocalForegroundPushesRead()
    {
        var list = LoadLocalForegroundPushes();
        foreach (var local in list)
            local.IsRead = true;
        Preferences.Default.Set(GetScopedForegroundPushKey(), JsonSerializer.Serialize(list));
    }

    private async void OnNotificationSelected(object sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not NotificationDisplayItem item)
            return;

        NotificationsList.SelectedItem = null;

        if (item.IsUnread)
        {
            item.IsRead = true;
            ApplyFilterAndSummary();

            if (item.Id > 0)
            {
                await _databaseService.MarkNotificationReadAsync(item.Id);
            }
            else
            {
                MarkLocalForegroundPushRead(item);
            }
        }

        if (!string.IsNullOrWhiteSpace(item.TargetRoute))
        {
            try
            {
                await Shell.Current.GoToAsync(item.TargetRoute);
            }
            catch (Exception)
            {
                // Fallback route handling if route requires parameters
            }
        }
    }

    public static void RecordForegroundPush(string? title, string? body, string? targetRoute = null)
    {
        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(body))
            return;

        var list = LoadLocalForegroundPushes();
        var cleanTitle = title ?? "Push Notification";
        var cleanBody = body ?? string.Empty;

        bool duplicate = list.FirstOrDefault() is { } latest &&
            string.Equals(latest.Title, cleanTitle, StringComparison.Ordinal) &&
            string.Equals(latest.Description, cleanBody, StringComparison.Ordinal) &&
            Math.Abs((DateTime.UtcNow - latest.Timestamp).TotalSeconds) < 10;

        if (duplicate)
            return;

        list.Insert(0, new AppNotification
        {
            Id = 0,
            Title = cleanTitle,
            Description = cleanBody,
            Timestamp = DateTime.UtcNow,
            IsRead = false,
            TargetRoute = targetRoute
        });

        if (list.Count > 30)
            list.RemoveRange(30, list.Count - 30);

        Preferences.Default.Set(GetScopedForegroundPushKey(), JsonSerializer.Serialize(list));
    }

    private static List<AppNotification> LoadLocalForegroundPushes()
    {
        try
        {
            var raw = Preferences.Default.Get(GetScopedForegroundPushKey(), string.Empty);
            return string.IsNullOrWhiteSpace(raw)
                ? []
                : JsonSerializer.Deserialize<List<AppNotification>>(raw) ?? [];
        }
        catch
        {
            return [];
        }
    }
}

public sealed class NotificationDisplayItem : INotifyPropertyChanged
{
    private bool _isRead;

    public NotificationDisplayItem(AppNotification source)
    {
        Id = source.Id;
        RawTitle = source.Title;
        Description = source.Description;
        TimestampUtc = source.Timestamp.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(source.Timestamp, DateTimeKind.Utc)
            : source.Timestamp.ToUniversalTime();
        _isRead = source.IsRead;
        TargetRoute = source.TargetRoute;
    }

    public int Id { get; }
    public string RawTitle { get; }
    public string Description { get; }
    public DateTime TimestampUtc { get; }
    public string? TargetRoute { get; }

    public bool IsEmail => RawTitle.StartsWith("✉️", StringComparison.Ordinal)
                        || RawTitle.Contains("Email", StringComparison.OrdinalIgnoreCase);

    public string ChannelBadge => IsEmail ? "✉️" : "🔔";

    public string DisplayTitle =>
        RawTitle.StartsWith("🔔 ", StringComparison.Ordinal) || RawTitle.StartsWith("✉️ ", StringComparison.Ordinal)
            ? RawTitle[2..].TrimStart()
            : RawTitle;

    public bool HasTargetRoute => !string.IsNullOrWhiteSpace(TargetRoute);

    public string FormattedTimestamp =>
        TimestampUtc.ToLocalTime().ToString("dd MMM yyyy, h:mm tt");

    public bool IsRead
    {
        get => _isRead;
        set
        {
            if (_isRead == value) return;
            _isRead = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsUnread));
            OnPropertyChanged(nameof(TitleFontAttributes));
            OnPropertyChanged(nameof(CardStrokeThickness));
            OnPropertyChanged(nameof(CardStrokeColor));
        }
    }

    public bool IsUnread => !IsRead;
    public FontAttributes TitleFontAttributes => IsUnread ? FontAttributes.Bold : FontAttributes.None;
    public double CardStrokeThickness => IsUnread ? 1.6 : 1.0;
    public Color CardStrokeColor => IsUnread ? Color.FromArgb("#9880E5") : Color.FromArgb("#CBD5E1");

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
