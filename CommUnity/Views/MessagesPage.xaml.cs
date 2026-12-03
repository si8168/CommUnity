using System.Net;
using System.Collections.ObjectModel;
using CommUnity.Shared.Models;

namespace CommUnity.Views;

public partial class MessagesPage : ContentPage, IQueryAttributable
{
    private const string BlockedUsersPrefKey = "blocked_chat_emails";
    private readonly DatabaseService _databaseService;
    private IDispatcherTimer? _pollTimer;
    private List<Message> _allMessages = new();
    private readonly ObservableCollection<ConversationThreadItem> _threads = new();
    private readonly ObservableCollection<ChatBubbleItem> _chatBubbles = new();
    private List<DatabaseService.ChatContact> _contacts = new();
    private HashSet<string> _blockedEmails = new(StringComparer.OrdinalIgnoreCase);
    private string? _activePartnerEmail;
    private string? _pendingRecipient;
    private string? _pendingPrefill;
    private bool _isLoading;
    private bool _followLatestMessages = true;

    public MessagesPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        ThreadsCollectionView.ItemsSource = _threads;
        ChatBubblesCollectionView.ItemsSource = _chatBubbles;
        LoadBlockedUsers();
    }

    public async void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("recipient", out var rec) && rec is not null)
            _pendingRecipient = Uri.UnescapeDataString(rec.ToString() ?? string.Empty).Trim();
        if (query.TryGetValue("prefill", out var pre) && pre is not null)
            _pendingPrefill = Uri.UnescapeDataString(pre.ToString() ?? string.Empty).Trim();

        if (!string.IsNullOrWhiteSpace(_pendingRecipient) && IsLoaded)
            await OpenPendingDeepLinkAsync();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        LoadBlockedUsers();
        await RefreshAllDataAsync(forceRefresh: true);

        if (!string.IsNullOrWhiteSpace(_pendingRecipient))
            await OpenPendingDeepLinkAsync();

        StartPolling();
    }

    protected override void OnDisappearing()
    {
        StopPolling();
        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed()
    {
        if (!BlockedUsersView.IsVisible)
            return base.OnBackButtonPressed();

        OnCloseBlockedUsersClicked(this, EventArgs.Empty);
        return true;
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

    private async Task OpenPendingDeepLinkAsync()
    {
        var recipient = _pendingRecipient;
        var prefill = _pendingPrefill;
        _pendingRecipient = null;
        _pendingPrefill = null;

        if (string.IsNullOrWhiteSpace(recipient))
            return;

        await OpenConversationAsync(recipient);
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
            _allMessages = await _databaseService.GetMessagesAsync(forceRefresh);
            try
            {
                _contacts = await _databaseService.GetChatContactsAsync(forceRefresh);
                ContactsLoadError.IsVisible = false;
                if (!string.IsNullOrWhiteSpace(_activePartnerEmail))
                    ActiveChatTitleLabel.Text = GetDisplayName(_activePartnerEmail);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or System.Text.Json.JsonException)
            {
                ContactsLoadErrorLabel.Text = _contacts.Count == 0
                    ? "Couldn’t load community members. Try again."
                    : "Couldn’t refresh community members. Showing the last loaded list.";
                ContactsLoadError.IsVisible = true;
            }

            if (!string.IsNullOrWhiteSpace(_activePartnerEmail))
                await RenderActiveThreadAsync(markRead: true);
            RenderInbox();
            if (NewChatView.IsVisible)
                RenderContacts();
            if (BlockedUsersView.IsVisible)
                RenderBlockedUsers();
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

                var displayName = GetDisplayName(partnerEmail);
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
                        t.LastMessagePreview.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(t => t.LastTimestamp)
            .ToList();

        var totalUnread = threads.Sum(t => t.UnreadCount);
        InboxSubtitleLabel.Text = totalUnread > 0
            ? $"{totalUnread} unread message{(totalUnread == 1 ? "" : "s")}"
            : $"{threads.Count} active conversation{(threads.Count == 1 ? "" : "s")}";

        for (var index = 0; index < threads.Count; index++)
        {
            var thread = threads[index];
            var existingIndex = -1;
            for (var candidate = index; candidate < _threads.Count; candidate++)
            {
                if (string.Equals(_threads[candidate].PartnerEmail, thread.PartnerEmail,
                    StringComparison.OrdinalIgnoreCase))
                {
                    existingIndex = candidate;
                    break;
                }
            }

            if (existingIndex < 0)
                _threads.Insert(index, thread);
            else
            {
                if (existingIndex != index)
                    _threads.Move(existingIndex, index);
                if (_threads[index] != thread)
                    _threads[index] = thread;
            }
        }

        while (_threads.Count > threads.Count)
            _threads.RemoveAt(_threads.Count - 1);
    }

    private void OnThreadSearchChanged(object sender, TextChangedEventArgs e) => RenderInbox();

    private async void OnInboxRefreshing(object sender, EventArgs e) =>
        await RefreshAllDataAsync(forceRefresh: true);

    private async void OnThreadTapped(object sender, TappedEventArgs e)
    {
        if (e.Parameter is ConversationThreadItem thread)
        {
            await OpenConversationAsync(thread.PartnerEmail);
        }
    }

    // =========================================================================
    // NEW CHAT & CONTACT PICKER
    // =========================================================================

    private void OnOpenNewChatClicked(object sender, EventArgs e)
    {
        InboxView.IsVisible = false;
        ChatThreadView.IsVisible = false;
        BlockedUsersView.IsVisible = false;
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

    private async void OnRetryContactsClicked(object sender, EventArgs e)
    {
        try
        {
            _contacts = await _databaseService.GetChatContactsAsync(forceRefresh: true);
            ContactsLoadError.IsVisible = false;
            if (!string.IsNullOrWhiteSpace(_activePartnerEmail))
                ActiveChatTitleLabel.Text = GetDisplayName(_activePartnerEmail);
            RenderContacts();
            RenderInbox();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or System.Text.Json.JsonException)
        {
            ContactsLoadErrorLabel.Text = "Couldn’t load community members. Try again.";
            ContactsLoadError.IsVisible = true;
        }
    }

    private void RenderContacts()
    {
        var query = ContactSearchEntry.Text?.Trim() ?? string.Empty;
        var myEmail = UserSession.CurrentUser?.Email ?? string.Empty;
        var filtered = _contacts
            .Where(c => !c.Email.Equals(myEmail, StringComparison.OrdinalIgnoreCase))
            .Where(c => !_blockedEmails.Contains(c.Email))
            .Where(c => string.IsNullOrWhiteSpace(query) ||
                        c.Username.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(c => new ContactDisplayItem(c.Username, c.Email, BuildInitials(c.Username)))
            .ToList();

        ContactsCollectionView.ItemsSource = filtered;

    }

    private async void OnContactSelected(object sender, TappedEventArgs e)
    {
        if (e.Parameter is ContactDisplayItem contact)
        {
            await OpenConversationAsync(contact.Email);
        }
    }

    // =========================================================================
    // ACTIVE CONVERSATION & CHAT BUBBLES
    // =========================================================================

    private async Task OpenConversationAsync(string partnerEmail)
    {
        var isNewConversation = !string.Equals(_activePartnerEmail, partnerEmail.Trim(),
            StringComparison.OrdinalIgnoreCase);
        _activePartnerEmail = partnerEmail.Trim();
        if (isNewConversation)
        {
            _chatBubbles.Clear();
            _followLatestMessages = true;
            ChatBubblesCollectionView.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepLastItemInView;
        }
        ActiveChatTitleLabel.Text = GetDisplayName(_activePartnerEmail);

        InboxView.IsVisible = false;
        NewChatView.IsVisible = false;
        BlockedUsersView.IsVisible = false;
        ChatThreadView.IsVisible = true;
        await RenderActiveThreadAsync(markRead: true);
        ScrollToLatestMessage();
    }

    private void OnBackToInboxClicked(object sender, EventArgs e)
    {
        _activePartnerEmail = null;
        ChatThreadView.IsVisible = false;
        NewChatView.IsVisible = false;
        BlockedUsersView.IsVisible = false;
        InboxView.IsVisible = true;
        RenderInbox();
    }

    private async Task RenderActiveThreadAsync(bool markRead)
    {
        if (string.IsNullOrWhiteSpace(_activePartnerEmail))
            return;

        var partnerEmail = _activePartnerEmail;
        var myEmail = UserSession.CurrentUser?.Email ?? string.Empty;
        var threadMessages = _allMessages
            .Where(m =>
                (m.SenderEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase) &&
                 m.ReceiverEmail.Equals(partnerEmail, StringComparison.OrdinalIgnoreCase)) ||
                (m.SenderEmail.Equals(partnerEmail, StringComparison.OrdinalIgnoreCase) &&
                 m.ReceiverEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(m => m.Timestamp)
            .ToList();

        var hasUnreadIncoming = threadMessages.Any(m =>
            m.ReceiverEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase) && !m.IsRead);

        if (markRead && hasUnreadIncoming &&
            await _databaseService.MarkThreadReadAsync(partnerEmail))
        {
            foreach (var msg in threadMessages.Where(m => m.ReceiverEmail.Equals(myEmail, StringComparison.OrdinalIgnoreCase)))
                msg.IsRead = true;
            RenderInbox();
        }

        if (!string.Equals(_activePartnerEmail, partnerEmail, StringComparison.OrdinalIgnoreCase))
            return;

        var latestBubbles = threadMessages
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

        var previousLatestId = _chatBubbles.LastOrDefault()?.Id;
        var followNewMessage = _followLatestMessages && latestBubbles.Count > 0 &&
            latestBubbles[^1].Id != previousLatestId;

        for (var index = 0; index < latestBubbles.Count; index++)
        {
            var bubble = latestBubbles[index];
            var existingIndex = -1;
            for (var candidate = index; candidate < _chatBubbles.Count; candidate++)
            {
                if (_chatBubbles[candidate].Id == bubble.Id)
                {
                    existingIndex = candidate;
                    break;
                }
            }

            if (existingIndex < 0)
                _chatBubbles.Insert(index, bubble);
            else
            {
                if (existingIndex != index)
                    _chatBubbles.Move(existingIndex, index);
                if (_chatBubbles[index] != bubble)
                    _chatBubbles[index] = bubble;
            }
        }

        while (_chatBubbles.Count > latestBubbles.Count)
            _chatBubbles.RemoveAt(_chatBubbles.Count - 1);

        if (followNewMessage)
            ScrollToLatestMessage();
    }

    private void OnChatBubblesScrolled(object sender, ItemsViewScrolledEventArgs e)
    {
        if (!ChatThreadView.IsVisible || _chatBubbles.Count == 0 || e.LastVisibleItemIndex < 0)
            return;

        _followLatestMessages = e.LastVisibleItemIndex >= _chatBubbles.Count - 1;
        ChatBubblesCollectionView.ItemsUpdatingScrollMode = _followLatestMessages
            ? ItemsUpdatingScrollMode.KeepLastItemInView
            : ItemsUpdatingScrollMode.KeepScrollOffset;
    }

    private void ScrollToLatestMessage()
    {
        Dispatcher.Dispatch(() =>
        {
            if (ChatThreadView.IsVisible && _chatBubbles.Count > 0)
                ChatBubblesCollectionView.ScrollTo(_chatBubbles.Count - 1,
                    position: ScrollToPosition.End, animate: false);
        });
    }

    private void OnChatInputChanged(object sender, TextChangedEventArgs e)
    {
        SendChatButton.IsVisible = !string.IsNullOrWhiteSpace(e.NewTextValue);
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
            ScrollToLatestMessage();
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            await DisplayAlert("User not found", "This account is no longer available.", "OK");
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

        var choice = await DisplayActionSheet($"Chat with {GetDisplayName(_activePartnerEmail)}", "Cancel", "Block this user", "Report conversation to Admin");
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
            $"Hide all messages from {GetDisplayName(_activePartnerEmail)}? You can unblock them anytime from the Blocked button.",
            "Block", "Cancel");
        if (!confirm) return;

        _blockedEmails.Add(_activePartnerEmail);
        SaveBlockedUsers();
        OnBackToInboxClicked(this, EventArgs.Empty);
    }

    private void OnManageBlockedClicked(object sender, EventArgs e)
    {
        InboxView.IsVisible = false;
        NewChatView.IsVisible = false;
        ChatThreadView.IsVisible = false;
        BlockedUsersView.IsVisible = true;
        RenderBlockedUsers();
    }

    private void OnCloseBlockedUsersClicked(object sender, EventArgs e)
    {
        BlockedUsersView.IsVisible = false;
        InboxView.IsVisible = true;
        RenderInbox();
    }

    private void RenderBlockedUsers()
    {
        BlockedUsersCollectionView.ItemsSource = _blockedEmails
            .Select(email =>
            {
                var displayName = GetDisplayName(email);
                return new BlockedUserItem(displayName, email, BuildInitials(displayName));
            })
            .OrderBy(user => user.DisplayName)
            .ToList();
    }

    private void OnUnblockUserClicked(object sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: string email } || !_blockedEmails.Remove(email))
            return;

        SaveBlockedUsers();
        RenderBlockedUsers();
        RenderInbox();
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

    private string GetDisplayName(string email)
    {
        var username = _contacts.FirstOrDefault(contact =>
            contact.Email.Equals(email, StringComparison.OrdinalIgnoreCase))?.Username;
        return string.IsNullOrWhiteSpace(username) ? "Unknown user" : username;
    }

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
    string Initials);

public sealed record BlockedUserItem(
    string DisplayName,
    string Email,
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
