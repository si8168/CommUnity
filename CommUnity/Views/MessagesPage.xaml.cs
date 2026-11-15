using System.Net;
using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class MessagesPage : ContentPage, IQueryAttributable
{
    private const string BlockedUsersPrefKey = "blocked_chat_emails";
    private readonly DatabaseService _databaseService;
    private IDispatcherTimer? _pollTimer;
    private List<Message> _allMessages = new();
    private List<DatabaseService.ChatContact> _contacts = new();
    private HashSet<string> _blockedEmails = new(StringComparer.OrdinalIgnoreCase);
    private string? _activePartnerEmail;
    private string? _pendingRecipient;
    private string? _pendingPrefill;
    private bool _isLoading;

    public MessagesPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        LoadBlockedUsers();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("recipient", out var rec) && rec is not null)
            _pendingRecipient = Uri.UnescapeDataString(rec.ToString() ?? string.Empty).Trim();
        if (query.TryGetValue("prefill", out var pre) && pre is not null)
            _pendingPrefill = Uri.UnescapeDataString(pre.ToString() ?? string.Empty).Trim();

        if (!string.IsNullOrWhiteSpace(_pendingRecipient) && IsLoaded)
            OpenPendingDeepLink();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        LoadBlockedUsers();
        await RefreshAllDataAsync(forceRefresh: true);

        if (!string.IsNullOrWhiteSpace(_pendingRecipient))
            OpenPendingDeepLink();

        StartPolling();
    }

    protected override void OnDisappearing()
    {
        StopPolling();
        base.OnDisappearing();
    }

    private void StartPolling()
    {
        StopPolling();
        _pollTimer = Dispatcher.CreateTimer();
        _pollTimer.Interval = TimeSpan.FromSeconds(8);
        _pollTimer.Tick += async (_, _) =>
        {
            if (Shell.Current?.CurrentPage == this && !_isLoading)
                await RefreshAllDataAsync(forceRefresh: true, silent: true);
        };
        _pollTimer.Start();
    }

    private void StopPolling()
    {
        if (_pollTimer is not null)
        {
            _pollTimer.Stop();
            _pollTimer = null;
        }
    }

    private void OpenPendingDeepLink()
    {
        var recipient = _pendingRecipient;
        var prefill = _pendingPrefill;
        _pendingRecipient = null;
        _pendingPrefill = null;

        if (string.IsNullOrWhiteSpace(recipient))
            return;

        OpenConversation(recipient);
        if (!string.IsNullOrWhiteSpace(prefill))
            ChatInputEntry.Text = prefill;
    }

    private async Task RefreshAllDataAsync(bool forceRefresh, bool silent = false)
    {
        if (_isLoading)
            return;

        _isLoading = true;
        try
        {
            var messagesTask = _databaseService.GetMessagesAsync(forceRefresh);
            var contactsTask = _databaseService.GetChatContactsAsync(forceRefresh);
            await Task.WhenAll(messagesTask, contactsTask);

            _allMessages = await messagesTask;
            _contacts = await contactsTask;

            RenderInbox();
            if (!string.IsNullOrWhiteSpace(_activePartnerEmail))
                await RenderActiveThreadAsync(markRead: true);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            if (!silent && Shell.Current?.CurrentPage == this)
                await DisplayAlert("Can't load messages", "The server isn't responding. Check your connection and try again.", "OK");
        }
        finally
        {
            _isLoading = false;
            InboxRefreshView.IsRefreshing = false;
        }
    }

    // =========================================================================
    // INBOX RENDERING & SEARCH
    // =========================================================================

    private void RenderInbox()
    {
        var myEmail = UserSession.CurrentUser?.Email ?? string.Empty;
        var filter = ThreadSearchEntry.Text?.Trim() ?? string.Empty;

        var visibleMessages = _allMessages
            .Where(m =>
            {
                var partner = GetPartnerEmail(m, myEmail);
                return !string.IsNullOrWhiteSpace(partner) && !_blockedEmails.Contains(partner);
            })
            .ToList();

        var threads = visibleMessages
            .GroupBy(m => GetPartnerEmail(m, myEmail), StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var partnerEmail = group.Key;
                var ordered = group.OrderByDescending(m => m.Timestamp).ToList();
                var latest = ordered.First();
                var unreadCount = ordered.Count(m =>
                    m.ReceiverEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase) && !m.IsRead);

                var contact = _contacts.FirstOrDefault(c =>
                    c.Email.Equals(partnerEmail, StringComparison.OrdinalIgnoreCase));
                var displayName = contact?.Username ?? partnerEmail.Split('@')[0];
                var initials = BuildInitials(displayName);
                var previewPrefix = latest.SenderEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase) ? "You: " : "";

                return new ConversationThreadItem(
                    partnerEmail,
                    displayName,
                    initials,
                    previewPrefix + latest.Content,
                    latest.Timestamp,
                    FormatRelativeTime(latest.Timestamp),
                    unreadCount,
                    unreadCount > 0);
            })
            .Where(t => string.IsNullOrWhiteSpace(filter) ||
                        t.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                        t.PartnerEmail.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                        t.LastMessagePreview.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(t => t.LastTimestamp)
            .ToList();

        var totalUnread = threads.Sum(t => t.UnreadCount);
        InboxSubtitleLabel.Text = totalUnread > 0
            ? $"{totalUnread} unread message{(totalUnread == 1 ? "" : "s")}"
            : $"{threads.Count} active conversation{(threads.Count == 1 ? "" : "s")}";

        ThreadsCollectionView.ItemsSource = threads;
    }

    private void OnThreadSearchChanged(object sender, TextChangedEventArgs e) => RenderInbox();

    private async void OnInboxRefreshing(object sender, EventArgs e) =>
        await RefreshAllDataAsync(forceRefresh: true);

    private async void OnThreadTapped(object sender, TappedEventArgs e)
    {
        if (e.Parameter is ConversationThreadItem thread)
        {
            OpenConversation(thread.PartnerEmail);
            await RenderActiveThreadAsync(markRead: true);
        }
    }

    // =========================================================================
    // NEW CHAT & CONTACT PICKER
    // =========================================================================

    private void OnOpenNewChatClicked(object sender, EventArgs e)
    {
        InboxView.IsVisible = false;
        ChatThreadView.IsVisible = false;
        NewChatView.IsVisible = true;
        ContactSearchEntry.Text = string.Empty;
        RenderContacts();
    }

    private void OnCloseNewChatClicked(object sender, EventArgs e)
    {
        NewChatView.IsVisible = false;
        InboxView.IsVisible = true;
    }

    private void OnContactSearchChanged(object sender, TextChangedEventArgs e) => RenderContacts();

    private void RenderContacts()
    {
        var query = ContactSearchEntry.Text?.Trim() ?? string.Empty;
        var filtered = _contacts
            .Where(c => !_blockedEmails.Contains(c.Email))
            .Where(c => string.IsNullOrWhiteSpace(query) ||
                        c.Username.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        c.Email.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(c => new ContactDisplayItem(c.Username, c.Email, c.Role, BuildInitials(c.Username)))
            .ToList();

        ContactsCollectionView.ItemsSource = filtered;

        var looksLikeEmail = query.Contains('@') && query.Contains('.');
        StartCustomEmailButton.IsVisible = looksLikeEmail &&
            !filtered.Any(c => c.Email.Equals(query, StringComparison.OrdinalIgnoreCase));
        if (StartCustomEmailButton.IsVisible)
            StartCustomEmailButton.Text = $"Chat with {query}";
    }

    private async void OnContactSelected(object sender, TappedEventArgs e)
    {
        if (e.Parameter is ContactDisplayItem contact)
        {
            OpenConversation(contact.Email);
            await RenderActiveThreadAsync(markRead: true);
        }
    }

    private async void OnStartCustomEmailClicked(object sender, EventArgs e)
    {
        var email = ContactSearchEntry.Text?.Trim() ?? string.Empty;
        if (!email.Contains('@'))
            return;

        OpenConversation(email);
        await RenderActiveThreadAsync(markRead: true);
    }

    // =========================================================================
    // ACTIVE CONVERSATION & CHAT BUBBLES
    // =========================================================================

    private void OpenConversation(string partnerEmail)
    {
        _activePartnerEmail = partnerEmail.Trim();
        var contact = _contacts.FirstOrDefault(c =>
            c.Email.Equals(_activePartnerEmail, StringComparison.OrdinalIgnoreCase));

        ActiveChatTitleLabel.Text = contact?.Username ?? _activePartnerEmail.Split('@')[0];
        ActiveChatEmailLabel.Text = _activePartnerEmail;

        InboxView.IsVisible = false;
        NewChatView.IsVisible = false;
        ChatThreadView.IsVisible = true;
    }

    private void OnBackToInboxClicked(object sender, EventArgs e)
    {
        _activePartnerEmail = null;
        ChatThreadView.IsVisible = false;
        NewChatView.IsVisible = false;
        InboxView.IsVisible = true;
        RenderInbox();
    }

    private async Task RenderActiveThreadAsync(bool markRead)
    {
        if (string.IsNullOrWhiteSpace(_activePartnerEmail))
            return;

        var myEmail = UserSession.CurrentUser?.Email ?? string.Empty;
        var threadMessages = _allMessages
            .Where(m =>
                (m.SenderEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase) &&
                 m.ReceiverEmail.Equals(_activePartnerEmail, StringComparison.OrdinalIgnoreCase)) ||
                (m.SenderEmail.Equals(_activePartnerEmail, StringComparison.OrdinalIgnoreCase) &&
                 m.ReceiverEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(m => m.Timestamp)
            .ToList();

        var hasUnreadIncoming = threadMessages.Any(m =>
            m.ReceiverEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase) && !m.IsRead);

        if (markRead && hasUnreadIncoming)
        {
            foreach (var msg in threadMessages.Where(m => m.ReceiverEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase)))
                msg.IsRead = true;
            _ = _databaseService.MarkThreadReadAsync(_activePartnerEmail);
            RenderInbox();
        }

        ChatBubblesCollectionView.ItemsSource = threadMessages
            .Select(m =>
            {
                var isOutgoing = m.SenderEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase);
                var timeStr = m.Timestamp.ToLocalTime().ToString("dd MMM, HH:mm");
                var footer = isOutgoing ? $"{timeStr} · {(m.IsRead ? "Read" : "Sent")}" : timeStr;
                return new ChatBubbleItem(
                    m.Id,
                    m.SenderEmail,
                    m.Content,
                    timeStr,
                    footer,
                    isOutgoing,
                    !isOutgoing,
                    isOutgoing ? "Unsend" : "Report");
            })
            .ToList();
    }

    private async void OnSendChatMessageClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_activePartnerEmail))
            return;

        var content = ChatInputEntry.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(content))
            return;

        SendChatButton.IsEnabled = false;
        try
        {
            var message = new Message
            {
                SenderEmail = UserSession.CurrentUser?.Email ?? string.Empty,
                ReceiverEmail = _activePartnerEmail,
                Content = content,
                Timestamp = DateTime.UtcNow
            };

            await _databaseService.SaveMessageAsync(message);
            ChatInputEntry.Text = string.Empty;
            await RefreshAllDataAsync(forceRefresh: true);
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            await DisplayAlert("User not found", "No registered account matches that email address.", "OK");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException)
        {
            await DisplayAlert("Send failed", "Could not send message. Check your connection and try again.", "OK");
        }
        finally
        {
            SendChatButton.IsEnabled = true;
        }
    }

    // =========================================================================
    // MESSAGE ACTIONS: UNSEND, BLOCK USER & REPORT ABUSE
    // =========================================================================

    private async void OnMessageSwipeActionInvoked(object sender, EventArgs e)
    {
        if (sender is SwipeItem { CommandParameter: ChatBubbleItem bubble })
            await HandleBubbleActionAsync(bubble);
    }

    private async void OnBubbleOptionsTapped(object sender, TappedEventArgs e)
    {
        if (e.Parameter is ChatBubbleItem bubble)
            await HandleBubbleActionAsync(bubble);
    }

    private async Task HandleBubbleActionAsync(ChatBubbleItem bubble)
    {
        if (bubble.IsOutgoing)
        {
            var confirm = await DisplayAlert("Unsend message?", "Remove this message from the conversation?", "Unsend", "Cancel");
            if (!confirm) return;

            try
            {
                var deleted = await _databaseService.DeleteMessageAsync(bubble.Id);
                if (deleted)
                    await RefreshAllDataAsync(forceRefresh: true);
                else
                    await DisplayAlert("Cannot unsend", "This message could not be removed.", "OK");
            }
            catch (Exception)
            {
                await DisplayAlert("Unsend failed", "Please check your connection and try again.", "OK");
            }
        }
        else
        {
            var action = await DisplayActionSheet("Message options", "Cancel", null, "Report message to Admin", "Block user");
            if (action == "Report message to Admin")
                await ReportMessageAsync(bubble);
            else if (action == "Block user")
                await BlockActivePartnerAsync();
        }
    }

    private async void OnChatSafetyMenuClicked(object sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_activePartnerEmail))
            return;

        var choice = await DisplayActionSheet($"Chat with {_activePartnerEmail}", "Cancel", "Block this user", "Report conversation to Admin");
        if (choice == "Block this user")
        {
            await BlockActivePartnerAsync();
        }
        else if (choice == "Report conversation to Admin")
        {
            var latestIncoming = _allMessages
                .Where(m => m.SenderEmail.Equals(_activePartnerEmail, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(m => m.Timestamp)
                .FirstOrDefault();

            if (latestIncoming is not null)
                await ReportMessageAsync(new ChatBubbleItem(latestIncoming.Id, latestIncoming.SenderEmail, latestIncoming.Content, "", "", false, true, "Report"));
            else
                await DisplayAlert("Nothing to report", "There are no incoming messages from this user yet.", "OK");
        }
    }

    private async Task ReportMessageAsync(ChatBubbleItem bubble)
    {
        var reason = await DisplayActionSheet("Select report reason", "Cancel", null,
            "Harassment or bullying", "Spam or scam", "Inappropriate content", "Safety concern");
        if (string.IsNullOrWhiteSpace(reason) || reason == "Cancel")
            return;

        try
        {
            await _databaseService.SubmitContentReportAsync(
                "Message",
                bubble.Id,
                reason,
                $"Sender: {bubble.SenderEmail} | Content: {bubble.Content}");
            await DisplayAlert("Report submitted", "Thank you. An administrator will review this message.", "OK");
        }
        catch (Exception)
        {
            await DisplayAlert("Report failed", "Could not submit the report right now. Please try again.", "OK");
        }
    }

    private async Task BlockActivePartnerAsync()
    {
        if (string.IsNullOrWhiteSpace(_activePartnerEmail))
            return;

        var confirm = await DisplayAlert("Block user?",
            $"Hide all messages from {_activePartnerEmail}? You can unblock them anytime from the Blocked button.",
            "Block", "Cancel");
        if (!confirm) return;

        _blockedEmails.Add(_activePartnerEmail);
        SaveBlockedUsers();
        OnBackToInboxClicked(this, EventArgs.Empty);
    }

    private async void OnManageBlockedClicked(object sender, EventArgs e)
    {
        if (_blockedEmails.Count == 0)
        {
            await DisplayAlert("No blocked users", "You haven't blocked any community members.", "OK");
            return;
        }

        var options = _blockedEmails.OrderBy(x => x).ToArray();
        var selected = await DisplayActionSheet("Tap a user to unblock", "Close", null, options);
        if (!string.IsNullOrWhiteSpace(selected) && selected != "Close" && _blockedEmails.Remove(selected))
        {
            SaveBlockedUsers();
            RenderInbox();
            await DisplayAlert("Unblocked", $"{selected} has been unblocked.", "OK");
        }
    }

    // =========================================================================
    // HELPERS & PREFERENCES
    // =========================================================================

    private void LoadBlockedUsers()
    {
        var raw = Preferences.Default.Get(BlockedUsersPrefKey, string.Empty);
        _blockedEmails = raw
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private void SaveBlockedUsers() =>
        Preferences.Default.Set(BlockedUsersPrefKey, string.Join(';', _blockedEmails));

    private static string GetPartnerEmail(Message m, string myEmail) =>
        m.SenderEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase)
            ? m.ReceiverEmail.Trim()
            : m.SenderEmail.Trim();

    private static string BuildInitials(string name)
    {
        var parts = name.Split([' ', '.', '_', '-'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
        return name.Length > 0 ? char.ToUpperInvariant(name[0]).ToString() : "?";
    }

    private static string FormatRelativeTime(DateTime utcTimestamp)
    {
        var local = utcTimestamp.ToLocalTime();
        var now = DateTime.Now;
        if (local.Date == now.Date)
            return local.ToString("HH:mm");
        if (local.Date == now.Date.AddDays(-1))
            return "Yesterday";
        return local.ToString("dd MMM");
    }
}

public sealed record ConversationThreadItem(
    string PartnerEmail,
    string DisplayName,
    string Initials,
    string LastMessagePreview,
    DateTime LastTimestamp,
    string LastTimestampText,
    int UnreadCount,
    bool HasUnread);

public sealed record ContactDisplayItem(
    string Username,
    string Email,
    string Role,
    string Initials);

public sealed record ChatBubbleItem(
    int Id,
    string SenderEmail,
    string Content,
    string TimestampText,
    string StatusFooterText,
    bool IsOutgoing,
    bool IsIncoming,
    string SwipeActionText);