using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using CommUnity.Services;
using Plugin.Firebase.CloudMessaging;

namespace CommUnity.Views;

public partial class Home : ContentPage
{
    private const string PrefsStreakKey = "CommUnity_StreakDays";
    private const string PrefsPollVoteKey = "CommUnity_PollVote";
    private const string PrefsVotesAKey = "CommUnity_VotesA";
    private const string PrefsVotesBKey = "CommUnity_VotesB";
    private const string PrefsClaimedPerksKey = "CommUnity_ClaimedPerks";
    private const string PrefsEquippedBadgeKey = "CommUnity_EquippedBadge";
    private const string PrefsSavedStatesKey = "CommUnity_SavedStates";

    private const int RainbowUnlockPoints = 180;
    private const int GalaxyUnlockPoints = 250;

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
    private readonly HashSet<string> _claimedPerkCodes = [];
    private readonly HashSet<string> _persistedActiveKeys = [];
    private readonly Dictionary<string, Guid> _pendingRewardRequests = [];

    private string _activeBulletinFilter = "ALL";
    private string _activeLearningFilter = "ALL";
    private string _equippedBadge = "NEIGHBOUR";
    private string? _userPollVote; // "A" or "B"
    private int _tickerIndex;
    private int _colorIndex;
    private int _unityPoints;
    private int _streakDays = 3;
    private int _votesA = 18;
    private int _votesB = 11;
    private int _reminderPerDay = 1;
    private bool _hasShownStartupAd = true;
    private bool _rewardActionBusy;
    private string? _pendingNoteId;
    private object? _editingTarget;

    private IDispatcherTimer? _wellnessTimer;
    private IDispatcherTimer? _tickerTimer;

    public bool IsAdminMode => UserSession.IsAdmin || (UserSession.CurrentUser?.Role?.Equals("Admin", StringComparison.OrdinalIgnoreCase) ?? false);

    public ObservableCollection<NewsStoryItem> NewsStories { get; } = [];
    public ObservableCollection<BulletinNoteItem> FilteredBulletinNotes { get; } = [];
    public ObservableCollection<LearningHubItem> FilteredLearningItems { get; } = [];
    public ObservableCollection<LocalEventItem> LocalEvents { get; } = [];
    public ObservableCollection<CommunityVideoItem> CommunityVideos { get; } = [];
    public ObservableCollection<CafePerkItem> CafePerks { get; } = [];

    private readonly DatabaseService _databaseService;

    public Home(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        BindingContext = this;

        LoadPersistedState();
        ConfigureHeroFocalHeight();
        SeedHubContent();
        ApplyTickerItem(0);
        RefreshPollUI(statusMessage: null);

        NewsCollectionView.ItemsSource = NewsStories;
        BulletinCollectionView.ItemsSource = FilteredBulletinNotes;
        LearningCollectionView.ItemsSource = FilteredLearningItems;
        EventsCarousel.ItemsSource = LocalEvents;
        VideosCollectionView.ItemsSource = CommunityVideos;
        CafesCarousel.ItemsSource = CafePerks;

        _reminderPerDay = Preferences.Default.Get("CommUnity_WellnessFreq", 1);
        ConfigureWellnessSchedule(_reminderPerDay, showConfirmation: false, startTimer: false);
    }

    private void LoadPersistedState()
    {
        _unityPoints = UnityPointsNotificationService.GetBalanceForUser(UserSession.CurrentUser);
        _streakDays = Preferences.Default.Get(PrefsStreakKey, 3);
        _votesA = Preferences.Default.Get(PrefsVotesAKey, 18);
        _votesB = Preferences.Default.Get(PrefsVotesBKey, 11);
        _userPollVote = Preferences.Default.Get<string?>(PrefsPollVoteKey, null);
        _equippedBadge = Preferences.Default.Get(PrefsEquippedBadgeKey, "NEIGHBOUR");

        _claimedPerkCodes.Clear();
        string perksJson = Preferences.Default.Get(PrefsClaimedPerksKey, "[]");
        try
        {
            var codes = JsonSerializer.Deserialize<string[]>(perksJson);
            if (codes is not null)
            {
                foreach (var c in codes)
                    _claimedPerkCodes.Add(c);
            }
        }
        catch { /* ignore malformed preferences */ }

        _persistedActiveKeys.Clear();
        string savedJson = Preferences.Default.Get(PrefsSavedStatesKey, "[]");
        try
        {
            var keys = JsonSerializer.Deserialize<string[]>(savedJson);
            if (keys is not null)
            {
                foreach (var k in keys)
                    _persistedActiveKeys.Add(k);
            }
        }
        catch { /* ignore malformed preferences */ }
    }

    private void SavePersistedState()
    {
        if (UserSession.CurrentUser is null)
            UnityPointsNotificationService.SetBalanceForUser(null, _unityPoints);
        Preferences.Default.Set(PrefsStreakKey, _streakDays);
        Preferences.Default.Set(PrefsVotesAKey, _votesA);
        Preferences.Default.Set(PrefsVotesBKey, _votesB);
        Preferences.Default.Set(PrefsClaimedPerksKey, JsonSerializer.Serialize(_claimedPerkCodes.ToArray()));
        Preferences.Default.Set(PrefsEquippedBadgeKey, _equippedBadge);
        Preferences.Default.Set(PrefsSavedStatesKey, JsonSerializer.Serialize(_persistedActiveKeys.ToArray()));

        if (_userPollVote is null)
            Preferences.Default.Remove(PrefsPollVoteKey);
        else
            Preferences.Default.Set(PrefsPollVoteKey, _userPollVote);
    }

    private void SetItemPersistedState(string key, bool isActive)
    {
        if (isActive)
            _persistedActiveKeys.Add(key);
        else
            _persistedActiveKeys.Remove(key);

        SavePersistedState();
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
            "news-1",
            "WEATHER",
            "⛈️",
            "WIND ALERT",
            "#1E3A5F",
            "#38BDF8",
            "Breezy evening ahead — secure bin lids & loose pots",
            "2h ago",
            "Gusty coastal breezes are expected tonight. Wheelie bins put out early should be tucked close to fences."));

        NewsStories.Add(new NewsStoryItem(
            "news-2",
            "COMMUNITY",
            "🌿",
            "GREEN SPACE",
            "#143D2E",
            "#34D399",
            "New native planting zone open at the reserve path",
            "Yesterday",
            "Local volunteers finished clearing invasive weeds along the creek walk and added fresh mulch."));

        NewsStories.Add(new NewsStoryItem(
            "news-3",
            "COUNCIL",
            "🚰",
            "WORKS NOTICE",
            "#3B2618",
            "#FB923C",
            "Scheduled water main flush near town centre Tuesday",
            "2d ago",
            "Brief pressure changes or slightly cloudy tap water may occur—run cold taps for 2 minutes if noticed."));

        var note1 = new BulletinNoteItem(
            "note-fruit-swap",
            "SWAP",
            "🍋 FRUIT SWAP",
            "Posted by Tane",
            "Lemon & Feijoa Box by Gate",
            "Freshly picked backyard lemons and feijoas free for anyone passing by on Oak Ave.",
            "#FEF08A",
            2);
        if (_persistedActiveKeys.Contains(note1.StateKey))
        {
            note1.IsInterested = true;
            note1.PointsAwarded = true;
        }
        _allBulletinNotes.Add(note1);

        var note2 = new BulletinNoteItem(
            "note-tool-lend",
            "TOOL",
            "🛠️ TOOL LEND",
            "Posted by Aroha",
            "Cordless Drill & Step Ladder Available",
            "Happy to lend out over the weekend for quick home or garden fixes.",
            "#BBF7D0",
            1);
        if (_persistedActiveKeys.Contains(note2.StateKey))
        {
            note2.IsInterested = true;
            note2.PointsAwarded = true;
        }
        _allBulletinNotes.Add(note2);

        var note3 = new BulletinNoteItem(
            "note-walk-meetup",
            "EVENT",
            "📣 MEETUP",
            "Posted by Organisers",
            "Friday Evening Neighbour Walk",
            "Easy 30-min stroll starting at the local park entrance at 5:30 PM.",
            "#BAE6FD",
            4);
        if (_persistedActiveKeys.Contains(note3.StateKey))
        {
            note3.IsInterested = true;
            note3.PointsAwarded = true;
        }
        _allBulletinNotes.Add(note3);

        RefreshBulletinFilter();

        var learn1 = new LearningHubItem(
            "learn-books",
            "BOOKS",
            "📖",
            "#38BDF8",
            "LIBRARY BOOK CLUB & SWAP",
            "Monthly Neighbourhood Book Swap & Shelf Picks",
            "Trade finished paperbacks, pick up local library reading lists, and join Thursday's cosy book chat.");
        if (_persistedActiveKeys.Contains(learn1.StateKey))
        {
            learn1.IsJoined = true;
            learn1.PointsAwarded = true;
        }
        _allLearningItems.Add(learn1);

        var learn2 = new LearningHubItem(
            "learn-tutoring",
            "TUTORING",
            "🎓",
            "#A78BFA",
            "TUTORING & STUDY CIRCLE",
            "After-School Homework & Study Buddies",
            "Quiet library study tables plus volunteer maths, reading & coding/tech help for local students.");
        if (_persistedActiveKeys.Contains(learn2.StateKey))
        {
            learn2.IsJoined = true;
            learn2.PointsAwarded = true;
        }
        _allLearningItems.Add(learn2);

        var learn3 = new LearningHubItem(
            "learn-holidays",
            "HOLIDAYS",
            "🏕️",
            "#34D399",
            "HOLIDAYS & HOMESCHOOL",
            "School Holiday Crafts & Homeschool Co-Op",
            "Nature scavenger hunts, science/art kits, and homeschool excursions shared by local parents.");
        if (_persistedActiveKeys.Contains(learn3.StateKey))
        {
            learn3.IsJoined = true;
            learn3.PointsAwarded = true;
        }
        _allLearningItems.Add(learn3);

        RefreshLearningFilter();

        var ev1 = new LocalEventItem(
            "event-parkrun",
            "Sat • 8:00 AM • Park Loop",
            "Saturday Morning Parkrun & Coffee",
            "Walk or jog 5K with neighbours, then grab a flat white nearby.");
        if (_persistedActiveKeys.Contains(ev1.StateKey))
        {
            ev1.IsGoing = true;
            ev1.PointsAwarded = true;
        }
        LocalEvents.Add(ev1);

        var ev2 = new LocalEventItem(
            "event-compost",
            "Sat • 10:30 AM • Community Shed",
            "DIY & Composting Mini-Workshop",
            "Learn quick fence/drain maintenance and home composting tips.");
        if (_persistedActiveKeys.Contains(ev2.StateKey))
        {
            ev2.IsGoing = true;
            ev2.PointsAwarded = true;
        }
        LocalEvents.Add(ev2);

        var ev3 = new LocalEventItem(
            "event-picnic",
            "Sun • 4:00 PM • Town Green",
            "Neighbourhood Picnic & Acoustic Jam",
            "Bring a rug, a plate to share, and say hello to new faces.");
        if (_persistedActiveKeys.Contains(ev3.StateKey))
        {
            ev3.IsGoing = true;
            ev3.PointsAwarded = true;
        }
        LocalEvents.Add(ev3);

        CommunityVideos.Add(new CommunityVideoItem(
            "Park Cleanup Recap (1:45)",
            "Saturday volunteers cleared 14 bags & planted native shrubs.",
            "01:45",
            "🌿",
            "#DCFCE7",
            "https://www.youtube.com/results?search_query=community+park+cleanup+volunteers+highlight"));

        CommunityVideos.Add(new CommunityVideoItem(
            "How Care Requests Work (0:50)",
            "Quick walkthrough on posting care requests and helping neighbours.",
            "00:50",
            "🤝",
            "#E0F2FE",
            "https://www.youtube.com/results?search_query=neighborhood+community+care+volunteers"));

        foreach (var perk in new[]
        {
            new CafePerkItem("☕ COFFEE UPGRADE", "Bean & Bloom Espresso", "Free size upgrade on any coffee or iced latte when you show your CommUnity app.", "UPGRADE-COFFEE"),
            new CafePerkItem("🎬 MOVIE PASS PERK", "Civic Cinema & Community Screenings", "Discounted or 2-for-1 neighbourhood movie pass for active helpers & event attendees.", "MOVIE2FOR1"),
            new CafePerkItem("🏊 POOL ENTRY PASS", "Local Aquatic & Rec Pool", "Free single lane/family splash pass reward for hitting community helper milestones.", "POOLPASS-FREE"),
            new CafePerkItem("🥐 FRESH BAKERY", "Sunny Side Bakehouse", "Free mini custard tart with any savoury pie purchase before 11 AM.", "SUNNYPIE")
        })
        {
            perk.IsClaimed = _claimedPerkCodes.Contains(perk.PromoCode);
            CafePerks.Add(perk);
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            LoadPersistedState();
            await RefreshPointsAsync();
            OnPropertyChanged(nameof(IsAdminMode));
            ConfigureHeroFocalHeight();
            ConfigureDashboard();
            UpdateFrequencyButtonsUI(_reminderPerDay);
            StartTickerAutoCycle();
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
        _tickerTimer?.Stop();
        _wellnessTimer?.Stop();
    }

    private async Task RefreshPointsAsync()
    {
        if (UserSession.CurrentUser is null)
            return;

        try
        {
            _unityPoints = await _databaseService.GetMyPointsAsync();
            UserSession.CurrentUser.PointsBalance = _unityPoints;
            UpdatePointsAndBadgeDisplays();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"[Points refresh failed]: {ex.Message}");
        }
    }

    private void StartTickerAutoCycle()
    {
        _tickerTimer?.Stop();
        _tickerTimer = Dispatcher.CreateTimer();
        _tickerTimer.Interval = TimeSpan.FromSeconds(6);
        _tickerTimer.Tick += (_, _) =>
        {
            _tickerIndex = (_tickerIndex + 1) % _tickerItems.Length;
            ApplyTickerItem(_tickerIndex);
        };
        _tickerTimer.Start();
    }

    private void ConfigureDashboard()
    {
        var user = UserSession.CurrentUser;
        string role = user?.Role ?? "Resident";
        bool isAdmin = IsAdminMode;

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

        UpdatePointsAndBadgeDisplays();

        ResidentPanel.IsVisible = !isAdmin && role.Equals("Resident", StringComparison.OrdinalIgnoreCase);
        VolunteerPanel.IsVisible = !isAdmin && role.Equals("Volunteer", StringComparison.OrdinalIgnoreCase);
        AdminPanel.IsVisible = isAdmin || role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
    }

    private void AdjustGuestPoints(int delta)
    {
        _unityPoints = Math.Max(0, _unityPoints + delta);
        SavePersistedState();
        UpdatePointsAndBadgeDisplays();
    }

    private async Task<string?> ApplyRewardActionAsync(string actionKey, bool isActive, string actionLabel)
    {
        if (UserSession.CurrentUser is null)
        {
            int roll = Random.Shared.Next(1, 101);
            int delta = isActive
                ? roll <= 65 ? Random.Shared.Next(2, 6)
                    : roll <= 82 ? -Random.Shared.Next(1, 3) : 0
                : roll <= 45 ? -Random.Shared.Next(1, 4) : 0;
            AdjustGuestPoints(delta);
            return FormatRewardMessage(actionLabel, isActive, delta);
        }

        string requestKey = $"{actionKey}:{isActive}";
        if (!_pendingRewardRequests.TryGetValue(requestKey, out Guid requestId))
        {
            requestId = Guid.NewGuid();
            _pendingRewardRequests[requestKey] = requestId;
        }

        try
        {
            var result = await _databaseService.ApplyRewardAsync(actionKey, isActive, requestId);
            _pendingRewardRequests.Remove(requestKey);
            _unityPoints = result.PointsBalance;
            UserSession.CurrentUser.PointsBalance = _unityPoints;
            UpdatePointsAndBadgeDisplays();
            return FormatRewardMessage(actionLabel, isActive, result.Delta);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            System.Diagnostics.Debug.WriteLine($"[Reward action failed]: {ex.Message}");
            return null;
        }
    }

    private static string FormatRewardMessage(string actionLabel, bool isActive, int delta) =>
        delta > 0 ? $"Nice! You earned +{delta} Unity Points for {actionLabel}."
        : delta < 0 ? $"{(isActive ? "A slip while" : "Backing out of")} {actionLabel} cost {-delta} Unity Points."
        : isActive ? $"Recorded {actionLabel}. No points changed this time."
        : $"Removed {actionLabel}. No points changed this time.";

    private bool HasRainbowUnlocked() => _unityPoints >= RainbowUnlockPoints;
    private bool HasGalaxyUnlocked() => _unityPoints >= GalaxyUnlockPoints;

    private string GetEquippedBadgeDisplayText() => _equippedBadge switch
    {
        "RAINBOW" when HasRainbowUnlocked() => "🌈 Rainbow Flex",
        "GALAXY" when HasGalaxyUnlocked() => "🌌 Galaxy Flex",
        _ => "🌱 Neighbour"
    };

    private void UpdatePointsAndBadgeDisplays()
    {
        if (_equippedBadge == "RAINBOW" && !HasRainbowUnlocked())
            _equippedBadge = "NEIGHBOUR";
        if (_equippedBadge == "GALAXY" && !HasGalaxyUnlocked())
            _equippedBadge = "NEIGHBOUR";

        PointsLabel.Text = $"{_unityPoints} Unity Points";
        StreakLabel.Text = $"{_streakDays}-Day Streak";
        HeroFocalPointsLabel.Text = $"{_unityPoints} pts";
        HeroFocalStreakLabel.Text = $"🔥 {_streakDays}-Day Streak";
        EquippedBadgeLabel.Text = GetEquippedBadgeDisplayText();
        PointsModalHeadline.Text = $"{_unityPoints} Unity Points • 🔥 {_streakDays}-Day Streak";

        bool rainbowReady = HasRainbowUnlocked();
        bool galaxyReady = HasGalaxyUnlocked();

        TierNeighbourStatusLabel.Text = _unityPoints >= 100
            ? "• 100 pts: Neighbour Hub Accent Ring ✅"
            : $"• 100 pts: Neighbour Hub Accent Ring ({100 - _unityPoints} pts away)";

        TierRainbowStatusLabel.Text = rainbowReady
            ? $"• {RainbowUnlockPoints} pts: 🌈 Rainbow Flex Badge ✅"
            : $"• {RainbowUnlockPoints} pts: 🌈 Rainbow Flex Badge ({RainbowUnlockPoints - _unityPoints} pts away)";

        TierGalaxyStatusLabel.Text = galaxyReady
            ? $"• {GalaxyUnlockPoints} pts: 🌌 Galaxy Flex Badge + Priority Pin ✅"
            : $"• {GalaxyUnlockPoints} pts: 🌌 Galaxy Flex Badge + Priority Pin ({GalaxyUnlockPoints - _unityPoints} pts away)";

        EquipRainbowButton.IsEnabled = rainbowReady;
        EquipRainbowButton.Text = _equippedBadge == "RAINBOW"
            ? "✓ 🌈 Rainbow Flex Equipped"
            : rainbowReady
                ? "Equip 🌈 Rainbow Flex Badge"
                : $"🔒 🌈 Rainbow Flex ({RainbowUnlockPoints} pts)";
        EquipRainbowButton.BackgroundColor = _equippedBadge == "RAINBOW"
            ? Color.FromArgb("#059669")
            : ResolveThemeColor("ThemeProfileBackgroundColor", Color.FromArgb("#E3EEF6"));
        EquipRainbowButton.TextColor = _equippedBadge == "RAINBOW"
            ? Colors.White
            : ResolveThemeColor("ThemeTextColor", Color.FromArgb("#172B54"));

        EquipGalaxyButton.IsEnabled = galaxyReady;
        EquipGalaxyButton.Text = _equippedBadge == "GALAXY"
            ? "✓ 🌌 Galaxy Flex Equipped"
            : galaxyReady
                ? "Equip 🌌 Galaxy Flex Badge"
                : $"🔒 🌌 Galaxy Flex ({GalaxyUnlockPoints} pts)";
        EquipGalaxyButton.BackgroundColor = _equippedBadge == "GALAXY"
            ? Color.FromArgb("#059669")
            : ResolveThemeColor("ThemeProfileBackgroundColor", Color.FromArgb("#E3EEF6"));
        EquipGalaxyButton.TextColor = _equippedBadge == "GALAXY"
            ? Colors.White
            : ResolveThemeColor("ThemeTextColor", Color.FromArgb("#172B54"));

        if (_equippedBadge == "GALAXY" && galaxyReady)
        {
            HeroFocalRing.Stroke = Color.FromArgb("#8B5CF6");
            HeroFocalIconLabel.Text = "🌌";
        }
        else if (_equippedBadge == "RAINBOW" && rainbowReady)
        {
            HeroFocalRing.Stroke = Color.FromArgb("#EC4899");
            HeroFocalIconLabel.Text = "🌈";
        }
        else
        {
            HeroFocalRing.Stroke = ResolveThemeColor("ThemeAccentColor", Color.FromArgb("#9880E5"));
            HeroFocalIconLabel.Text = "🏡";
        }

    }

    private void OnCycleEquippedBadgeTapped(object sender, TappedEventArgs e)
    {
        var available = new List<string> { "NEIGHBOUR" };
        if (HasRainbowUnlocked()) available.Add("RAINBOW");
        if (HasGalaxyUnlocked()) available.Add("GALAXY");

        int idx = available.IndexOf(_equippedBadge);
        _equippedBadge = available[(idx + 1) % available.Count];
        SavePersistedState();
        UpdatePointsAndBadgeDisplays();
    }

    private void OnEquipRainbowClicked(object sender, EventArgs e)
    {
        if (!HasRainbowUnlocked()) return;
        _equippedBadge = "RAINBOW";
        SavePersistedState();
        UpdatePointsAndBadgeDisplays();
    }

    private void OnEquipGalaxyClicked(object sender, EventArgs e)
    {
        if (!HasGalaxyUnlocked()) return;
        _equippedBadge = "GALAXY";
        SavePersistedState();
        UpdatePointsAndBadgeDisplays();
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

    private void OnPointsStreakTapped(object sender, TappedEventArgs e)
    {
        UpdatePointsAndBadgeDisplays();
        PointsRewardsOverlay.IsVisible = true;
    }

    private void OnClosePointsOverlayClicked(object sender, EventArgs e)
    {
        PointsRewardsOverlay.IsVisible = false;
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
        StartTickerAutoCycle(); // Reset auto-cycle countdown after manual tap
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

    // ================= ADMIN EDIT OVERLAY FOR HUB ITEMS =================
    private void OnEditNewsItemClicked(object sender, EventArgs e)
    {
        if (!IsAdminMode || sender is not Button { CommandParameter: NewsStoryItem story }) return;
        _editingTarget = story;
        AdminEditContextLabel.Text = $"Editing News • {story.Category}";
        AdminEditTitleEntry.Text = story.Headline;
        AdminEditBodyEditor.Text = story.Summary;
        AdminEditOverlay.IsVisible = true;
    }

    private void OnEditBulletinNoteClicked(object sender, EventArgs e)
    {
        if (!IsAdminMode || sender is not Button { CommandParameter: BulletinNoteItem note }) return;
        _editingTarget = note;
        AdminEditContextLabel.Text = $"Editing Bulletin • {note.Tag}";
        AdminEditTitleEntry.Text = note.Title;
        AdminEditBodyEditor.Text = note.Body;
        AdminEditOverlay.IsVisible = true;
    }

    private void OnEditLearningItemClicked(object sender, EventArgs e)
    {
        if (!IsAdminMode || sender is not Button { CommandParameter: LearningHubItem item }) return;
        _editingTarget = item;
        AdminEditContextLabel.Text = $"Editing Learning Hub • {item.CategoryLabel}";
        AdminEditTitleEntry.Text = item.Title;
        AdminEditBodyEditor.Text = item.Detail;
        AdminEditOverlay.IsVisible = true;
    }

    private void OnEditLocalEventClicked(object sender, EventArgs e)
    {
        if (!IsAdminMode || sender is not Button { CommandParameter: LocalEventItem ev }) return;
        _editingTarget = ev;
        AdminEditContextLabel.Text = $"Editing Local Event • {ev.WhenWhere}";
        AdminEditTitleEntry.Text = ev.EventName;
        AdminEditBodyEditor.Text = ev.Description;
        AdminEditOverlay.IsVisible = true;
    }

    private void OnCancelAdminEditClicked(object sender, EventArgs e)
    {
        _editingTarget = null;
        AdminEditOverlay.IsVisible = false;
    }

    private async void OnSaveAdminEditClicked(object sender, EventArgs e)
    {
        string newTitle = AdminEditTitleEntry.Text?.Trim() ?? string.Empty;
        string newBody = AdminEditBodyEditor.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(newTitle) || string.IsNullOrWhiteSpace(newBody))
        {
            await DisplayAlert("Missing Fields", "Please provide both a title and description.", "OK");
            return;
        }

        switch (_editingTarget)
        {
            case NewsStoryItem story:
                int idx = NewsStories.IndexOf(story);
                if (idx >= 0)
                {
                    NewsStories[idx] = story with { Headline = newTitle, Summary = newBody };
                }
                break;
            case BulletinNoteItem note:
                note.Title = newTitle;
                note.Body = newBody;
                break;
            case LearningHubItem learn:
                learn.Title = newTitle;
                learn.Detail = newBody;
                break;
            case LocalEventItem ev:
                ev.EventName = newTitle;
                ev.Description = newBody;
                break;
        }

        _editingTarget = null;
        AdminEditOverlay.IsVisible = false;
    }

    // ================= BULLETIN BOARD WITH TOGGLEABLE INTEREST & CHANCE POINTS =================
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
        if (_rewardActionBusy) return;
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

        string id = _pendingNoteId ??= $"note-{Guid.NewGuid():N}";
        var created = new BulletinNoteItem(id, catKey, selectedCategory, author, title, body, color, 0)
        {
            PointsAwarded = true
        };

        _rewardActionBusy = true;
        try
        {
            string? message = await ApplyRewardActionAsync($"pin:{id}", true, "pinning a note");
            if (message is null)
            {
                await DisplayAlert("Note Not Pinned", "The reward action could not be saved to the API. Please try again.", "OK");
                return;
            }

            _allBulletinNotes.Insert(0, created);
            _pendingNoteId = null;
            RefreshBulletinFilter();
            NewNoteTitleEntry.Text = string.Empty;
            NewNoteBodyEntry.Text = string.Empty;
            PinNoteComposer.IsVisible = false;
            await DisplayAlert("Note Pinned", message, "OK");
        }
        finally { _rewardActionBusy = false; }
    }

    private async void OnBulletinInterestClicked(object sender, EventArgs e)
    {
        if (_rewardActionBusy || sender is not Button { CommandParameter: BulletinNoteItem note })
            return;

        _rewardActionBusy = true;
        try
        {
            bool isActive = !note.IsInterested;
            string? message = isActive && UserSession.CurrentUser is null && note.PointsAwarded
                ? $"Marked interested in \"{note.Title}\"."
                : await ApplyRewardActionAsync(note.StateKey, isActive, $"interest in \"{note.Title}\"");
            if (message is null)
            {
                await DisplayAlert("Interest Not Saved", "The reward action could not be saved to the API. Please try again.", "OK");
                return;
            }

            note.IsInterested = isActive;
            note.InterestedCount = Math.Max(0, note.InterestedCount + (isActive ? 1 : -1));
            SetItemPersistedState(note.StateKey, isActive);
            if (isActive) note.PointsAwarded = true;
            await DisplayAlert(isActive ? "Interest Updated" : "Interest Removed", message, "OK");
        }
        finally { _rewardActionBusy = false; }
    }

    // ================= LIBRARY, LEARNING & EVENTS (TOGGLEABLE & ANTI-FARM) =================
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
        if (_rewardActionBusy || sender is not Button { CommandParameter: LearningHubItem item })
            return;

        _rewardActionBusy = true;
        try
        {
            bool isActive = !item.IsJoined;
            string? message = isActive && UserSession.CurrentUser is null && item.PointsAwarded
                ? $"Saved \"{item.Title}\" to your learning list."
                : await ApplyRewardActionAsync(item.StateKey, isActive, $"joining \"{item.Title}\"");
            if (message is null)
            {
                await DisplayAlert("List Not Saved", "The reward action could not be saved to the API. Please try again.", "OK");
                return;
            }

            item.IsJoined = isActive;
            SetItemPersistedState(item.StateKey, isActive);
            if (isActive) item.PointsAwarded = true;
            await DisplayAlert(isActive ? $"{item.Icon} {item.Title}" : "Removed from List", message, "OK");
        }
        finally { _rewardActionBusy = false; }
    }

    private async void OnRsvpEventClicked(object sender, EventArgs e)
    {
        if (_rewardActionBusy || sender is not Button { CommandParameter: LocalEventItem item })
            return;

        _rewardActionBusy = true;
        try
        {
            bool isActive = !item.IsGoing;
            string? message = isActive && UserSession.CurrentUser is null && item.PointsAwarded
                ? $"RSVP active for {item.EventName}."
                : await ApplyRewardActionAsync(item.StateKey, isActive, $"RSVP for {item.EventName}");
            if (message is null)
            {
                await DisplayAlert("RSVP Not Saved", "The reward action could not be saved to the API. Please try again.", "OK");
                return;
            }

            item.IsGoing = isActive;
            SetItemPersistedState(item.StateKey, isActive);
            if (isActive) item.PointsAwarded = true;
            await DisplayAlert(isActive ? "RSVP Updated" : "RSVP Cancelled", message, "OK");
        }
        finally { _rewardActionBusy = false; }
    }

    private async void OnWatchVideoClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: CommunityVideoItem video })
        {
            bool openLink = await DisplayAlert(
                $"{video.ThumbnailEmoji} {video.Title}",
                $"{video.Subtitle}\nDuration: {video.Duration}\n\nOpen video in your browser/YouTube app?",
                "Watch",
                "Close");

            if (openLink && Uri.TryCreate(video.VideoUrl, UriKind.Absolute, out var uri))
            {
                await Launcher.Default.OpenAsync(uri);
            }
        }
    }

    private async void OnClaimPerkClicked(object sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: CafePerkItem perk })
            return;

        await Clipboard.Default.SetTextAsync(perk.PromoCode);

        if (!perk.IsClaimed)
        {
            perk.IsClaimed = true;
            _claimedPerkCodes.Add(perk.PromoCode);
            SavePersistedState();
            await DisplayAlert(
                perk.CafeName,
                $"{perk.OfferText}\n\nPerk Code: {perk.PromoCode} (copied! One claim per perk).",
                "Awesome");
        }
        else
        {
            await DisplayAlert(
                perk.CafeName,
                $"You already claimed this perk once. Code {perk.PromoCode} was copied again for convenience.",
                "OK");
        }
    }

    // ================= PERSISTED POLL & WELLNESS QUOTE =================
    private void OnVoteOptionAClicked(object sender, EventArgs e)
    {
        if (_userPollVote == "A")
        {
            RefreshPollUI("Already voted for Bakery Pie & Flat White!");
            return;
        }

        if (_userPollVote == "B")
        {
            _votesB = Math.Max(0, _votesB - 1);
        }

        _votesA++;
        _userPollVote = "A";
        SavePersistedState();
        RefreshPollUI("Saved vote: Bakery Pie & Flat White!");
    }

    private void OnVoteOptionBClicked(object sender, EventArgs e)
    {
        if (_userPollVote == "B")
        {
            RefreshPollUI("Already voted for Almond Croissant & Cold Brew!");
            return;
        }

        if (_userPollVote == "A")
        {
            _votesA = Math.Max(0, _votesA - 1);
        }

        _votesB++;
        _userPollVote = "B";
        SavePersistedState();
        RefreshPollUI("Saved vote: Almond Croissant & Cold Brew!");
    }

    private void RefreshPollUI(string? statusMessage)
    {
        int total = Math.Max(1, _votesA + _votesB);
        int pctA = (int)Math.Round(_votesA * 100.0 / total);
        int pctB = 100 - pctA;

        PollOptionAButton.Text = _userPollVote == "A"
            ? $"✓ 🥧 Bakery Pie & Flat White ({pctA}%)"
            : $"🥧 Bakery Pie & Flat White ({pctA}%)";

        PollOptionBButton.Text = _userPollVote == "B"
            ? $"✓ 🥐 Almond Croissant & Cold Brew ({pctB}%)"
            : $"🥐 Almond Croissant & Cold Brew ({pctB}%)";

        PollResultLabel.Text = statusMessage ?? (_userPollVote is not null
            ? $"Your vote is saved ({total} total votes)"
            : "Tap an option to cast your local vote!");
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
    string Id,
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
    private string _title;
    private string _body;

    public BulletinNoteItem(string id, string categoryKey, string tag, string postedBy, string title, string body, string cardColor, int interestedCount)
    {
        Id = id;
        CategoryKey = categoryKey;
        Tag = tag;
        PostedBy = postedBy;
        _title = title;
        _body = body;
        CardColor = cardColor;
        _interestedCount = interestedCount;
    }

    public string Id { get; }
    public string StateKey => $"bulletin:{Id}";
    public bool PointsAwarded { get; set; }

    public string CategoryKey { get; }
    public string Tag { get; }
    public string PostedBy { get; }
    public string CardColor { get; }

    public string Title
    {
        get => _title;
        set
        {
            if (_title != value)
            {
                _title = value;
                OnPropertyChanged();
            }
        }
    }

    public string Body
    {
        get => _body;
        set
        {
            if (_body != value)
            {
                _body = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsInterested
    {
        get => _isInterested;
        set
        {
            if (_isInterested != value)
            {
                _isInterested = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ActionButtonText));
                OnPropertyChanged(nameof(ActionButtonBgColor));
            }
        }
    }

    public string ActionButtonText => IsInterested ? "✓ Interested (Tap to Undo)" : "🙋 I'm Interested";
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
    private string _title;
    private string _detail;

    public LearningHubItem(string id, string categoryKey, string icon, string accentColor, string categoryLabel, string title, string detail)
    {
        Id = id;
        CategoryKey = categoryKey;
        Icon = icon;
        AccentColor = accentColor;
        CategoryLabel = categoryLabel;
        _title = title;
        _detail = detail;
    }

    public string Id { get; }
    public string StateKey => $"learning:{Id}";
    public bool PointsAwarded { get; set; }

    public string CategoryKey { get; }
    public string Icon { get; }
    public string AccentColor { get; }
    public string CategoryLabel { get; }

    public string Title
    {
        get => _title;
        set
        {
            if (_title != value)
            {
                _title = value;
                OnPropertyChanged();
            }
        }
    }

    public string Detail
    {
        get => _detail;
        set
        {
            if (_detail != value)
            {
                _detail = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsJoined
    {
        get => _isJoined;
        set
        {
            if (_isJoined != value)
            {
                _isJoined = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ActionButtonText));
                OnPropertyChanged(nameof(ActionButtonBgColor));
            }
        }
    }

    public string ActionButtonText => IsJoined ? "✓ Joined / Saved (Tap to Leave)" : "Save / Join";
    public string ActionButtonBgColor => IsJoined ? "#059669" : "#475569";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class LocalEventItem : INotifyPropertyChanged
{
    private bool _isGoing;
    private string _eventName;
    private string _description;

    public LocalEventItem(string id, string whenWhere, string eventName, string description)
    {
        Id = id;
        WhenWhere = whenWhere;
        _eventName = eventName;
        _description = description;
    }

    public string Id { get; }
    public string StateKey => $"event:{Id}";
    public bool PointsAwarded { get; set; }

    public string WhenWhere { get; }

    public string EventName
    {
        get => _eventName;
        set
        {
            if (_eventName != value)
            {
                _eventName = value;
                OnPropertyChanged();
            }
        }
    }

    public string Description
    {
        get => _description;
        set
        {
            if (_description != value)
            {
                _description = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsGoing
    {
        get => _isGoing;
        set
        {
            if (_isGoing != value)
            {
                _isGoing = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(RsvpButtonText));
                OnPropertyChanged(nameof(RsvpButtonBgColor));
            }
        }
    }

    public string RsvpButtonText => IsGoing ? "✓ Going (Tap to Cancel)" : "I'm Going";
    public string RsvpButtonBgColor => IsGoing ? "#059669" : "#0284C7";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed record CommunityVideoItem(
    string Title,
    string Subtitle,
    string Duration,
    string ThumbnailEmoji,
    string ThumbnailBgColor,
    string VideoUrl);

public sealed class CafePerkItem : INotifyPropertyChanged
{
    private bool _isClaimed;

    public CafePerkItem(string badge, string cafeName, string offerText, string promoCode)
    {
        Badge = badge;
        CafeName = cafeName;
        OfferText = offerText;
        PromoCode = promoCode;
    }

    public string Badge { get; }
    public string CafeName { get; }
    public string OfferText { get; }
    public string PromoCode { get; }

    public bool IsClaimed
    {
        get => _isClaimed;
        set
        {
            if (_isClaimed != value)
            {
                _isClaimed = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ClaimButtonText));
                OnPropertyChanged(nameof(ClaimButtonBgColor));
            }
        }
    }

    public string ClaimButtonText => IsClaimed ? "✓ Claimed (Copy Code)" : "Claim Perk Code";
    public string ClaimButtonBgColor => IsClaimed ? "#059669" : "#9880E5";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
