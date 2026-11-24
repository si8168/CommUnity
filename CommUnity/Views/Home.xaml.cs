using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using CommUnity.Services;
using Plugin.Firebase.CloudMessaging;

namespace CommUnity.Views;

public partial class Home : ContentPage
{
    private static readonly HttpClient _aiHttpClient = new() { Timeout = TimeSpan.FromSeconds(8) };

    private readonly KoreroTickerItem[] _tickerItems =
    [
        new("🗑️", "Weekly Household Tip",
            "Bin night reminder: Put your wheelie bins out by 7:00 AM Thursday morning so collection runs smoothly!",
            true, "⏰ Set Phone Alarm for Bin Night", 19, 30),
        new("🌱", "Community Event",
            "Community Garden working bee this Saturday at 9:00 AM — free sausage sizzle & tools provided!",
            true, "⏰ Set Reminder for Saturday 9 AM", 8, 15),
        new("☕", "Local Perks Update",
            "New coffee upgrades, movie passes, pool entry & library picks are live below for active neighbours.",
            false, string.Empty, 0, 0),
        new("⚠️", "Street Safety Notice",
            "Planned water & road maintenance near Main St tomorrow — no alarm needed, just allow an extra 5 mins.",
            false, string.Empty, 0, 0)
    ];

    private readonly string[] _stickyColors =
    [
        "#FEF08A",
        "#BBF7D0",
        "#FDE68A",
        "#BAE6FD"
    ];

    private readonly List<BulletinNoteItem> _allBulletinNotes = [];
    private readonly List<LearningHubItem> _allLearningItems = [];
    private string _activeBulletinFilter = "ALL";
    private string _activeLearningFilter = "ALL";
    private int _tickerIndex;
    private int _colorIndex;
    private int _karmaPoints = 140;
    private int _streakDays = 3;
    private int _votesA = 18;
    private int _votesB = 11;
    private int _reminderPerDay = 1;
    private bool _hasShownStartupAd = true;
    private IDispatcherTimer? _wellnessTimer;

    public ObservableCollection<NewsStoryItem> NewsStories { get; } = [];
    public ObservableCollection<BulletinNoteItem> FilteredBulletinNotes { get; } = [];
    public ObservableCollection<LearningHubItem> FilteredLearningItems { get; } = [];
    public ObservableCollection<LocalEventItem> LocalEvents { get; } = [];
    public ObservableCollection<CommunityVideoItem> CommunityVideos { get; } = [];
    public ObservableCollection<CafePerkItem> CafePerks { get; } = [];

    public Home()
    {
        InitializeComponent();
        ConfigureHeroFocalHeight();
        SeedHubContent();
        ApplyTickerItem(0);

        NewsCollectionView.ItemsSource = NewsStories;
        BulletinCollectionView.ItemsSource = FilteredBulletinNotes;
        LearningCollectionView.ItemsSource = FilteredLearningItems;
        EventsCarousel.ItemsSource = LocalEvents;
        VideosCollectionView.ItemsSource = CommunityVideos;
        CafesCarousel.ItemsSource = CafePerks;

        _reminderPerDay = Preferences.Default.Get("CommUnity_WellnessFreq", 1);
        ConfigureWellnessSchedule(_reminderPerDay, showConfirmation: false, startTimer: false);
    }

    private void ConfigureHeroFocalHeight()
    {
        var displayInfo = DeviceDisplay.Current.MainDisplayInfo;
        if (displayInfo.Height > 0 && displayInfo.Density > 0)
        {
            double logicalScreenHeight = displayInfo.Height / displayInfo.Density;
            double targetHeight = Math.Clamp(logicalScreenHeight * 0.32, 235, 310);
            HeroFocalCard.MinimumHeightRequest = targetHeight;
        }
    }

    private void SeedHubContent()
    {
        NewsStories.Add(new NewsStoryItem(
            "WEATHER",
            "⛈️",
            "WIND ALERT",
            "#1E3A5F",
            "#38BDF8",
            "Breezy evening ahead — secure bin lids & loose pots",
            "2h ago",
            "Gusty coastal breezes are expected tonight. Wheelie bins put out early should be tucked close to fences."));

        NewsStories.Add(new NewsStoryItem(
            "COMMUNITY",
            "🌿",
            "GREEN SPACE",
            "#143D2E",
            "#34D399",
            "New native planting zone open at the reserve path",
            "Yesterday",
            "Local volunteers finished clearing invasive weeds along the creek walk and added fresh mulch."));

        NewsStories.Add(new NewsStoryItem(
            "COUNCIL",
            "🚰",
            "WORKS NOTICE",
            "#3B2618",
            "#FB923C",
            "Scheduled water main flush near town centre Tuesday",
            "2d ago",
            "Brief pressure changes or slightly cloudy tap water may occur—run cold taps for 2 minutes if noticed."));

        _allBulletinNotes.Add(new BulletinNoteItem(
            "SWAP",
            "🍋 FRUIT SWAP",
            "Posted by Tane",
            "Lemon & Feijoa Box by Gate",
            "Freshly picked backyard lemons and feijoas free for anyone passing by on Oak Ave.",
            "#FEF08A",
            2));

        _allBulletinNotes.Add(new BulletinNoteItem(
            "TOOL",
            "🛠️ TOOL LEND",
            "Posted by Aroha",
            "Cordless Drill & Step Ladder Available",
            "Happy to lend out over the weekend for quick home or garden fixes.",
            "#BBF7D0",
            1));

        _allBulletinNotes.Add(new BulletinNoteItem(
            "EVENT",
            "📣 MEETUP",
            "Posted by Organisers",
            "Friday Evening Neighbour Walk",
            "Easy 30-min stroll starting at the local park entrance at 5:30 PM.",
            "#BAE6FD",
            4));

        RefreshBulletinFilter();

        _allLearningItems.Add(new LearningHubItem(
            "BOOKS",
            "📖",
            "#38BDF8",
            "LIBRARY BOOK CLUB & SWAP",
            "Monthly Neighbourhood Book Swap & Shelf Picks",
            "Trade finished paperbacks, pick up local library reading lists, and join Thursday's cosy book chat."));

        _allLearningItems.Add(new LearningHubItem(
            "TUTORING",
            "🎓",
            "#A78BFA",
            "TUTORING & STUDY CIRCLE",
            "After-School Homework & Study Buddies",
            "Quiet library study tables plus volunteer maths, reading & coding/tech help for local students."));

        _allLearningItems.Add(new LearningHubItem(
            "HOLIDAYS",
            "🏕️",
            "#34D399",
            "HOLIDAYS & HOMESCHOOL",
            "School Holiday Crafts & Homeschool Co-Op",
            "Nature scavenger hunts, science/art kits, and homeschool excursions shared by local parents."));

        RefreshLearningFilter();

        LocalEvents.Add(new LocalEventItem(
            "Sat • 8:00 AM • Park Loop",
            "Saturday Morning Parkrun & Coffee",
            "Walk or jog 5K with neighbours, then grab a flat white nearby."));

        LocalEvents.Add(new LocalEventItem(
            "Sat • 10:30 AM • Community Shed",
            "DIY & Composting Mini-Workshop",
            "Learn quick fence/drain maintenance and home composting tips."));

        LocalEvents.Add(new LocalEventItem(
            "Sun • 4:00 PM • Town Green",
            "Neighbourhood Picnic & Acoustic Jam",
            "Bring a rug, a plate to share, and say hello to new faces."));

        CommunityVideos.Add(new CommunityVideoItem(
            "Park Cleanup Recap (1:45)",
            "Saturday volunteers cleared 14 bags & planted native shrubs.",
            "01:45",
            "https://www.youtube.com/results?search_query=community+park+cleanup+volunteers"));

        CommunityVideos.Add(new CommunityVideoItem(
            "How Care Requests Work (0:50)",
            "Quick walkthrough on posting care requests and helping neighbours.",
            "00:50",
            "https://www.youtube.com/results?search_query=neighborhood+community+volunteering"));

        CafePerks.Add(new CafePerkItem(
            "☕ COFFEE UPGRADE",
            "Bean & Bloom Espresso",
            "Free size upgrade on any coffee or iced latte when you show your CommUnity app.",
            "UPGRADE-COFFEE"));

        CafePerks.Add(new CafePerkItem(
            "🎬 MOVIE PASS PERK",
            "Civic Cinema & Community Screenings",
            "Discounted or 2-for-1 neighbourhood movie pass for active helpers & event attendees.",
            "MOVIE2FOR1"));

        CafePerks.Add(new CafePerkItem(
            "🏊 POOL ENTRY PASS",
            "Local Aquatic & Rec Pool",
            "Free single lane/family splash pass reward for hitting community helper milestones.",
            "POOLPASS-FREE"));

        CafePerks.Add(new CafePerkItem(
            "🥐 FRESH BAKERY",
            "Sunny Side Bakehouse",
            "Free mini custard tart with any savoury pie purchase before 11 AM.",
            "SUNNYPIE"));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            ConfigureHeroFocalHeight();
            ConfigureDashboard();
            UpdateFrequencyButtonsUI(_reminderPerDay);
            StartWellnessTimerIfConfigured();
            await FetchAndPrintFcmTokenAsync();

            if (!_hasShownStartupAd)
            {
                _hasShownStartupAd = true;
                SponsorAdOverlay.IsVisible = true;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Home OnAppearing error]: {ex}");
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _wellnessTimer?.Stop();
    }

    private void ConfigureDashboard()
    {
        var user = UserSession.CurrentUser;
        string role = user?.Role ?? "Resident";
        bool isAdmin = UserSession.IsAdmin;

        string greetingPrefix = DateTime.Now.Hour switch
        {
            < 12 => "Good morning",
            < 18 => "Good afternoon",
            _ => "Good evening"
        };

        WelcomeLabel.Text = user is not null
            ? $"{greetingPrefix}, {user.Username}!"
            : $"{greetingPrefix} to CommUnity!";

        PersonalSubtextLabel.Text = user is not null
            ? $"Great having you here, {user.Username} — check what's happening locally."
            : "Your local hub for care, volunteer action, news & perks";

        UpdateKarmaDisplays();

        ResidentPanel.IsVisible = !isAdmin && role.Equals("Resident", StringComparison.OrdinalIgnoreCase);
        VolunteerPanel.IsVisible = !isAdmin && role.Equals("Volunteer", StringComparison.OrdinalIgnoreCase);
        AdminPanel.IsVisible = isAdmin || role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
    }

    private void UpdateKarmaDisplays()
    {
        KarmaLabel.Text = $"{_karmaPoints} Karma";
        StreakLabel.Text = $"{_streakDays}-Day Streak";
        HeroFocalKarmaLabel.Text = $"{_karmaPoints} Karma";
        HeroFocalStreakLabel.Text = $"🔥 {_streakDays}-Day Streak";
        KarmaModalHeadline.Text = $"{_karmaPoints} Karma • 🔥 {_streakDays}-Day Streak";
    }

    private async Task FetchAndPrintFcmTokenAsync()
    {
        try
        {
            await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
            var token = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();
            System.Diagnostics.Debug.WriteLine($"FCM_TOKEN_DEBUG: {token}");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error getting FCM token: {ex.Message}");
        }
    }

    private void OnKarmaStreakTapped(object sender, TappedEventArgs e)
    {
        UpdateKarmaDisplays();
        KarmaRewardsOverlay.IsVisible = true;
    }

    private void OnCloseKarmaOverlayClicked(object sender, EventArgs e)
    {
        KarmaRewardsOverlay.IsVisible = false;
    }

    private void ApplyTickerItem(int index)
    {
        var item = _tickerItems[index];
        TickerEmojiLabel.Text = item.Emoji;
        TickerCategoryLabel.Text = item.Category;
        TickerLabel.Text = item.Message;
        TickerAlarmButton.IsVisible = item.SupportsAlarm;
        if (item.SupportsAlarm)
        {
            TickerAlarmButton.Text = item.AlarmButtonLabel;
        }
    }

    private void OnNextTickerClicked(object sender, EventArgs e)
    {
        _tickerIndex = (_tickerIndex + 1) % _tickerItems.Length;
        ApplyTickerItem(_tickerIndex);
    }

    private async void OnSetTickerAlarmClicked(object sender, EventArgs e)
    {
        var item = _tickerItems[_tickerIndex];
        if (!item.SupportsAlarm)
            return;

        try
        {
#if ANDROID
            var intent = new Android.Content.Intent(Android.Provider.AlarmClock.ActionSetAlarm);
            intent.PutExtra(Android.Provider.AlarmClock.ExtraMessage, $"CommUnity: {item.Category}");
            intent.PutExtra(Android.Provider.AlarmClock.ExtraHour, item.AlarmHour);
            intent.PutExtra(Android.Provider.AlarmClock.ExtraMinutes, item.AlarmMinute);
            intent.PutExtra(Android.Provider.AlarmClock.ExtraSkipUi, false);
            intent.AddFlags(Android.Content.ActivityFlags.NewTask);
            Android.App.Application.Context.StartActivity(intent);
#else
            await DisplayAlert(
                "Reminder Ready",
                $"Set an alarm on your phone for {item.AlarmHour:D2}:{item.AlarmMinute:D2} — {item.Category}.",
                "OK");
#endif
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Alarm Intent fallback]: {ex.Message}");
            await DisplayAlert(
                "Set Alarm in Clock App",
                $"Open your Clock app and set an alarm for {item.AlarmHour:D2}:{item.AlarmMinute:D2} ({item.Category}).",
                "OK");
        }
    }

    private async void OnNewsItemTapped(object sender, TappedEventArgs e)
    {
        if (e.Parameter is NewsStoryItem story)
        {
            await DisplayAlert($"{story.VisualEmoji} {story.Category} • {story.TimeAgo}", $"{story.Headline}\n\n{story.Summary}", "Close");
        }
    }

    private async void OnOpenFixItChecklistClicked(object sender, EventArgs e)
    {
        await DisplayAlert(
            "Quick DIY Fix-It Checklist",
            "• Loose fence paling: Exterior wood screws + drill\n• Slow outdoor drain: Drain grate cleaner + gloves\n• Overgrown verge/hedge: Hand loppers or shears\n\nNeed backup? Post a Care Request or Report if it needs council help.",
            "Got It");
    }

    private async void OnCopyBunningsCodeClicked(object sender, EventArgs e)
    {
        await Clipboard.Default.SetTextAsync("BUNNINGS10");
        await DisplayAlert("Code Copied", "Promo code BUNNINGS10 copied to your clipboard!", "OK");
    }

    // ================= BULLETIN BOARD WITH STATEFUL BUTTONS =================
    private void RefreshBulletinFilter()
    {
        FilteredBulletinNotes.Clear();
        var matches = _activeBulletinFilter == "ALL"
            ? _allBulletinNotes
            : _allBulletinNotes.Where(n => n.CategoryKey.Equals(_activeBulletinFilter, StringComparison.OrdinalIgnoreCase));

        foreach (var note in matches)
        {
            FilteredBulletinNotes.Add(note);
        }
    }

    private void OnFilterBulletinClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: string filterKey })
        {
            _activeBulletinFilter = filterKey;
            RefreshBulletinFilter();
        }
    }

    private void OnTogglePinComposerClicked(object sender, EventArgs e)
    {
        PinNoteComposer.IsVisible = !PinNoteComposer.IsVisible;
    }

    private async void OnAddBulletinNoteClicked(object sender, EventArgs e)
    {
        string title = NewNoteTitleEntry.Text?.Trim() ?? string.Empty;
        string body = NewNoteBodyEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body))
        {
            await DisplayAlert("Missing Details", "Please enter both a note title and short details.", "OK");
            return;
        }

        string selectedCategory = NoteCategoryPicker.SelectedItem?.ToString() ?? "📌 NEIGHBOUR NOTE";
        string catKey = selectedCategory.Contains("SWAP") ? "SWAP"
            : selectedCategory.Contains("TOOL") ? "TOOL"
            : "EVENT";

        string color = _stickyColors[_colorIndex % _stickyColors.Length];
        _colorIndex++;

        string author = UserSession.CurrentUser?.Username is { Length: > 0 } name
            ? $"Posted by {name}"
            : "Posted by Neighbour";

        _allBulletinNotes.Insert(0, new BulletinNoteItem(catKey, selectedCategory, author, title, body, color, 0));
        RefreshBulletinFilter();

        NewNoteTitleEntry.Text = string.Empty;
        NewNoteBodyEntry.Text = string.Empty;
        PinNoteComposer.IsVisible = false;

        _karmaPoints += 10;
        UpdateKarmaDisplays();
    }

    private async void OnBulletinInterestClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: BulletinNoteItem note } && !note.IsInterested)
        {
            note.IsInterested = true;
            note.InterestedCount++;
            _karmaPoints += 2;
            UpdateKarmaDisplays();
            await DisplayAlert(
                "Interest Confirmed! 🙋",
                $"We've notified {note.PostedBy.Replace("Posted by ", "")} that you're interested in \"{note.Title}\". (+2 Karma added!)",
                "Sweet");
        }
    }

    // ================= LIBRARY & LEARNING HUB WITH STATEFUL BUTTONS =================
    private void RefreshLearningFilter()
    {
        FilteredLearningItems.Clear();
        var matches = _activeLearningFilter == "ALL"
            ? _allLearningItems
            : _allLearningItems.Where(i => i.CategoryKey.Equals(_activeLearningFilter, StringComparison.OrdinalIgnoreCase));

        foreach (var item in matches)
        {
            FilteredLearningItems.Add(item);
        }
    }

    private void OnFilterLearningClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: string filterKey })
        {
            _activeLearningFilter = filterKey;
            RefreshLearningFilter();
        }
    }

    private async void OnJoinLearningClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: LearningHubItem item } && !item.IsJoined)
        {
            item.IsJoined = true;
            _karmaPoints += 3;
            UpdateKarmaDisplays();
            await DisplayAlert(
                $"{item.Icon} {item.Title}",
                $"Saved to your learning list!\n\n{item.Detail}\n\n+3 Karma earned!",
                "Awesome");
        }
    }

    private async void OnRsvpEventClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: LocalEventItem item } && !item.IsGoing)
        {
            item.IsGoing = true;
            _karmaPoints += 5;
            UpdateKarmaDisplays();
            await DisplayAlert("You're Going! ⭐", $"RSVP confirmed for {item.EventName} ({item.WhenWhere}). +5 Karma added!", "Sweet");
        }
    }

    private async void OnWatchVideoClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: CommunityVideoItem video })
        {
            bool openLink = await DisplayAlert(
                video.Title,
                $"{video.Subtitle}\n\nOpen video highlight in browser?",
                "Open",
                "Close");

            if (openLink && Uri.TryCreate(video.VideoUrl, UriKind.Absolute, out var uri))
            {
                await Launcher.Default.OpenAsync(uri);
            }
        }
    }

    private async void OnClaimPerkClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: CafePerkItem perk })
        {
            await Clipboard.Default.SetTextAsync(perk.PromoCode);
            await DisplayAlert(
                perk.CafeName,
                $"{perk.OfferText}\n\nPerk Code: {perk.PromoCode} (copied to clipboard!)",
                "Awesome");
        }
    }

    // ================= POLL & AI-GENERATED WELLNESS SPARK =================
    private void OnVoteOptionAClicked(object sender, EventArgs e)
    {
        _votesA++;
        UpdatePollLabels("Voted for Bakery Pie & Flat White!");
    }

    private void OnVoteOptionBClicked(object sender, EventArgs e)
    {
        _votesB++;
        UpdatePollLabels("Voted for Almond Croissant & Cold Brew!");
    }

    private void UpdatePollLabels(string statusMessage)
    {
        int total = Math.Max(1, _votesA + _votesB);
        int pctA = (int)Math.Round(_votesA * 100.0 / total);
        int pctB = 100 - pctA;

        PollOptionAButton.Text = $"🥧 Bakery Pie & Flat White ({pctA}%)";
        PollOptionBButton.Text = $"🥐 Almond Croissant & Cold Brew ({pctB}%)";
        PollResultLabel.Text = $"{statusMessage} ({total} total votes)";
    }

    private async void OnNewKindnessClicked(object sender, EventArgs e)
    {
        GenerateSparkButton.IsEnabled = false;
        GenerateSparkButton.Text = "Loading...";
        try
        {
            string spark = await GenerateAiKindnessSparkAsync();
            KindnessLabel.Text = spark;
        }
        finally
        {
            GenerateSparkButton.Text = "Next Quote";
            GenerateSparkButton.IsEnabled = true;
        }
    }

    private static async Task<string> GenerateAiKindnessSparkAsync()
    {
        string userName = UserSession.CurrentUser?.Username is { Length: > 0 } u ? u : "neighbour";
        string timeOfDay = DateTime.Now.Hour switch
        {
            < 12 => "morning",
            < 18 => "afternoon",
            _ => "evening"
        };

        try
        {
            string prompt = Uri.EscapeDataString(
                $"Write one warm, uplifting, original 1-sentence daily wellness and neighbourly kindness quote for {userName} this {timeOfDay}. Return only the quote in quotation marks.");
            string url = $"https://text.pollinations.ai/{prompt}?seed={Random.Shared.Next(1, 999999)}";
            string response = await _aiHttpClient.GetStringAsync(url);
            string cleaned = response.Trim();
            if (cleaned.Length is >= 15 and <= 240 && !cleaned.StartsWith("<"))
            {
                return cleaned.StartsWith("“") || cleaned.StartsWith("\"") ? cleaned : $"“{cleaned}”";
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AI Spark fallback]: {ex.Message}");
        }

        string[] openers =
        [
            "Take a slow deep breath,",
            "Pause for a mindful moment,",
            "Step outside for fresh air,",
            "Carry calm energy today,"
        ];
        string[] middles =
        [
            "hydrate and stretch your shoulders,",
            "notice one good thing on your street,",
            "check in with a neighbour or friend,",
            "celebrate a small win from today,"
        ];
        string[] closers =
        [
            "because kindness ripples further than we ever see.",
            "and let your warmth brighten someone else's day.",
            "knowing small acts build a stronger community.",
            "and give yourself credit for showing up."
        ];

        return $"“{openers[Random.Shared.Next(openers.Length)]} {middles[Random.Shared.Next(middles.Length)]} {closers[Random.Shared.Next(closers.Length)]}”";
    }

    private void OnSetReminderFrequencyClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: string param } && int.TryParse(param, out int freq))
        {
            _reminderPerDay = freq;
            Preferences.Default.Set("CommUnity_WellnessFreq", freq);
            ConfigureWellnessSchedule(freq, showConfirmation: true, startTimer: true);
        }
    }

    private void UpdateFrequencyButtonsUI(int activeFreq)
    {
        Button[] buttons = [Freq0Btn, Freq1Btn, Freq2Btn, Freq3Btn];
        var activeBg = ResolveThemeColor("ThemeAccentColor", Color.FromArgb("#9880E5"));
        var inactiveBg = ResolveThemeColor("ThemeProfileBackgroundColor", Color.FromArgb("#E3EEF6"));
        var inactiveFg = ResolveThemeColor("ThemeTextColor", Color.FromArgb("#172B54"));

        for (int i = 0; i < buttons.Length; i++)
        {
            bool isSelected = i == activeFreq;
            buttons[i].BackgroundColor = isSelected ? activeBg : inactiveBg;
            buttons[i].TextColor = isSelected ? Colors.White : inactiveFg;
            buttons[i].FontAttributes = isSelected ? FontAttributes.Bold : FontAttributes.None;
        }
    }

    private static Color ResolveThemeColor(string key, Color fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var val) == true && val is Color color)
            return color;
        return fallback;
    }

    private void StartWellnessTimerIfConfigured()
    {
        _wellnessTimer?.Stop();

        if (_reminderPerDay <= 0)
            return;

        double intervalHours = 24.0 / _reminderPerDay;
        _wellnessTimer = Dispatcher.CreateTimer();
        _wellnessTimer.Interval = TimeSpan.FromHours(intervalHours);
        _wellnessTimer.Tick += async (_, _) =>
        {
            string freshSpark = await GenerateAiKindnessSparkAsync();
            MainThread.BeginInvokeOnMainThread(() =>
            {
                KindnessLabel.Text = freshSpark;
                ShowWellnessPopup();
            });
        };
        _wellnessTimer.Start();
    }

    private async void ConfigureWellnessSchedule(int timesPerDay, bool showConfirmation, bool startTimer)
    {
        _wellnessTimer?.Stop();
        UpdateFrequencyButtonsUI(timesPerDay);

        if (timesPerDay <= 0)
        {
            ReminderScheduleBadge.Text = "Off";
            if (showConfirmation)
                await DisplayAlert("Wellness Reminders Off", "Daily wellness & kindness pop-ups are paused.", "OK");
            return;
        }

        ReminderScheduleBadge.Text = $"{timesPerDay}x / day";

        if (startTimer)
        {
            StartWellnessTimerIfConfigured();
        }

        if (showConfirmation)
        {
            string timingNote = timesPerDay switch
            {
                1 => "Once a day (every 24 hours)",
                2 => "Twice a day (every 12 hours)",
                3 => "3 times a day (morning, afternoon & evening)",
                _ => $"{timesPerDay}x daily"
            };
            await DisplayAlert("Wellness Reminder Set ✨", $"Updated to {timesPerDay}x / day: {timingNote}.", "Awesome");
        }
    }

    private async void OnPreviewWellnessPopupClicked(object sender, EventArgs e)
    {
        string freshSpark = await GenerateAiKindnessSparkAsync();
        KindnessLabel.Text = freshSpark;
        ShowWellnessPopup();
    }

    private void ShowWellnessPopup()
    {
        string name = UserSession.CurrentUser?.Username is { Length: > 0 } u ? u : "Neighbour";
        WellnessPopupGreeting.Text = $"Take a breath, {name}!";
        WellnessPopupQuote.Text = KindnessLabel.Text;
        WellnessPopupScheduleNote.Text = _reminderPerDay > 0
            ? $"Scheduled check-in ({_reminderPerDay}x daily)"
            : "Wellness check-in preview";
        WellnessPopupOverlay.IsVisible = true;
    }

    private void OnDismissWellnessPopupClicked(object sender, EventArgs e)
    {
        WellnessPopupOverlay.IsVisible = false;
        _karmaPoints += 2;
        UpdateKarmaDisplays();
    }

    // ================= SHARE, SPONSOR & SAFE NAVIGATION =================
    private async void OnInviteNeighbourClicked(object sender, EventArgs e)
    {
        await Share.Default.RequestAsync(new ShareTextRequest
        {
            Title = "Join CommUnity",
            Text = "Come join our neighbourhood hub on CommUnity — care requests, local reports, events, and neighbour perks!"
        });
    }

    private void OnShowSponsorAdClicked(object sender, EventArgs e)
    {
        SponsorAdOverlay.IsVisible = true;
    }

    private void OnCloseSponsorAdClicked(object sender, EventArgs e)
    {
        SponsorAdOverlay.IsVisible = false;
    }

    private async void OnGrabAdCodeClicked(object sender, EventArgs e)
    {
        SponsorAdOverlay.IsVisible = false;
        await Clipboard.Default.SetTextAsync("CORNER15");
        await DisplayAlert("Promo Copied", "Code CORNER15 copied to your clipboard!", "OK");
    }

    private async Task SafeNavigateAsync(string route, string fallbackMessage)
    {
        try
        {
            await Shell.Current.GoToAsync(route);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine($"[Home navigation fallback for '{route}']: {ex.Message}");
            await DisplayAlert("Navigation", fallbackMessage, "OK");
        }
    }

    private async void OnViewReportsClicked(object sender, EventArgs e) =>
        await SafeNavigateAsync(
            nameof(ReportsPage),
            "Could not open Reports right now—try opening Reports from the navigation bar.");

    private async void OnRequestCareClicked(object sender, EventArgs e) =>
        await SafeNavigateAsync(
            nameof(CreateCareRequestPage),
            "Could not open Care Requests right now—try opening Care Requests from the navigation bar.");

    private async void OnViewTasksClicked(object sender, EventArgs e) =>
        await SafeNavigateAsync(
            "//VolunteerTasks",
            "Volunteer Tasks isn't available right now—check the navigation menu or Care Requests to help out!");

    private async void OnOpenAdminPanelClicked(object sender, EventArgs e) =>
        await SafeNavigateAsync(
            "//AdminPanel",
            "Admin Panel isn't available for the current account or route.");
}

public sealed record KoreroTickerItem(
    string Emoji,
    string Category,
    string Message,
    bool SupportsAlarm,
    string AlarmButtonLabel,
    int AlarmHour,
    int AlarmMinute);

public sealed record NewsStoryItem(
    string Category,
    string VisualEmoji,
    string VisualTag,
    string VisualBgColor,
    string AccentColor,
    string Headline,
    string TimeAgo,
    string Summary);

public sealed class BulletinNoteItem : INotifyPropertyChanged
{
    private int _interestedCount;
    private bool _isInterested;

    public BulletinNoteItem(string categoryKey, string tag, string postedBy, string title, string body, string cardColor, int interestedCount)
    {
        CategoryKey = categoryKey;
        Tag = tag;
        PostedBy = postedBy;
        Title = title;
        Body = body;
        CardColor = cardColor;
        _interestedCount = interestedCount;
    }

    public string CategoryKey { get; }
    public string Tag { get; }
    public string PostedBy { get; }
    public string Title { get; }
    public string Body { get; }
    public string CardColor { get; }

    public bool IsInterested
    {
        get => _isInterested;
        set
        {
            if (_isInterested != value)
            {
                _isInterested = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanExpressInterest));
                OnPropertyChanged(nameof(ActionButtonText));
                OnPropertyChanged(nameof(ActionButtonBgColor));
            }
        }
    }

    public bool CanExpressInterest => !IsInterested;
    public string ActionButtonText => IsInterested ? "✓ Interested (+2 ★)" : "🙋 I'm Interested";
    public string ActionButtonBgColor => IsInterested ? "#059669" : "#0F172A";

    public int InterestedCount
    {
        get => _interestedCount;
        set
        {
            if (_interestedCount != value)
            {
                _interestedCount = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(InterestSummary));
            }
        }
    }

    public string InterestSummary => InterestedCount == 1
        ? "1 neighbour interested"
        : $"{InterestedCount} neighbours interested";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class LearningHubItem : INotifyPropertyChanged
{
    private bool _isJoined;

    public LearningHubItem(string categoryKey, string icon, string accentColor, string categoryLabel, string title, string detail)
    {
        CategoryKey = categoryKey;
        Icon = icon;
        AccentColor = accentColor;
        CategoryLabel = categoryLabel;
        Title = title;
        Detail = detail;
    }

    public string CategoryKey { get; }
    public string Icon { get; }
    public string AccentColor { get; }
    public string CategoryLabel { get; }
    public string Title { get; }
    public string Detail { get; }

    public bool IsJoined
    {
        get => _isJoined;
        set
        {
            if (_isJoined != value)
            {
                _isJoined = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanJoin));
                OnPropertyChanged(nameof(ActionButtonText));
                OnPropertyChanged(nameof(ActionButtonBgColor));
            }
        }
    }

    public bool CanJoin => !IsJoined;
    public string ActionButtonText => IsJoined ? "✓ Saved (+3 ★)" : "Save / Join (+3 Karma)";
    public string ActionButtonBgColor => IsJoined ? "#059669" : "#475569";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class LocalEventItem : INotifyPropertyChanged
{
    private bool _isGoing;

    public LocalEventItem(string whenWhere, string eventName, string description)
    {
        WhenWhere = whenWhere;
        EventName = eventName;
        Description = description;
    }

    public string WhenWhere { get; }
    public string EventName { get; }
    public string Description { get; }

    public bool IsGoing
    {
        get => _isGoing;
        set
        {
            if (_isGoing != value)
            {
                _isGoing = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanRsvp));
                OnPropertyChanged(nameof(RsvpButtonText));
                OnPropertyChanged(nameof(RsvpButtonBgColor));
            }
        }
    }

    public bool CanRsvp => !IsGoing;
    public string RsvpButtonText => IsGoing ? "✓ Going (+5 ★)" : "I'm Going (+5 Karma)";
    public string RsvpButtonBgColor => IsGoing ? "#059669" : "#0284C7";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed record CommunityVideoItem(string Title, string Subtitle, string Duration, string VideoUrl);

public sealed record CafePerkItem(string Badge, string CafeName, string OfferText, string PromoCode);