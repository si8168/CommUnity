using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CommUnity.Helpers;
using CommUnity.Services;
using CommUnity.Shared.Models;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
using Plugin.Firebase.CloudMessaging;

namespace CommUnity.Views;

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b ? !b : true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b ? !b : false;
}

public partial class Home : ContentPage
{
    private const string PrefsPrefix = "CommUnity_State_";
    private const string PrefsBulletinNotesKey = "CommUnity_BulletinNotes_v2";
    private const string PrefsLastBulletinPostDateKey = "CommUnity_LastBulletinPostDate_v1";
    private const string PrefsLastActivityCountKey = "CommUnity_LastActivityCount_v1";
    private const string PrefsStreakDaysKey = "CommUnity_StreakDays_v1";
    private const string PrefsLastActiveDateKey = "CommUnity_LastActiveDate_v1";
    private const string PrefsEquippedBadgeKey = "CommUnity_EquippedBadge_v1";
    private const string PrefsClaimedPerksKey = "CommUnity_ClaimedPerks_v1";

    private const int HomeBulletinMaxItems = 5;
    private const int AllNoticesPageSize = 6;
    private const int SpamClickPenaltyPoints = 5;

    private const int NeighbourRingUnlockPoints = 100;
    private const int RainbowUnlockPoints = 180;
    private const int GalaxyUnlockPoints = 250;
    private const int TierUnlockBonusPoints = 35;

    private static readonly HttpClient _aiHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(8)
    };

    private static readonly HttpClient _newsHttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(8)
    };

    private readonly ArticleImageService _articleImageService = new();
    private readonly SemaphoreSlim _articleImageGate = new(4);

    private DatabaseService _databaseService =
        Application.Current?.Handler?.MauiContext?.Services?.GetService<DatabaseService>()
        ?? new DatabaseService(new LocationService());

    private readonly List<BulletinNoteItem> _allBulletinNotes = [];
    private readonly List<LearningHubItem> _allLearningItems = [];
    private readonly HashSet<string> _persistedActiveKeys = [];
    private readonly HashSet<string> _dailyInterestRolledIds = [];
    private readonly HashSet<string> _claimedPerkCodes = [];
    private readonly Dictionary<string, int> _interestTapCounts = [];
    private readonly Dictionary<string, Guid> _pendingRewardRequests = new();

    private string? _pendingNoteId;
    private bool _rewardActionBusy;
    private bool _hasShownStartupAd;

    private int _unityPoints;
    private int _streakDays = 1;
    private string _equippedBadge = "NEIGHBOUR";
    private int _votesA = 24;
    private int _votesB = 15;
    private string? _userPollVote;
    private int _reminderPerDay = 1;
    private int _tickerIndex;
    private int _colorIndex;
    private string _activeBulletinFilter = "ALL";
    private string _activeLearningFilter = "ALL";

    private int _allNoticesCurrentPage = 1;
    private string _allNoticesSearchQuery = string.Empty;

    private object? _editingTarget;
    private string _selectedNewsEmoji = "📰";

    private IDispatcherTimer? _tickerTimer;
    private IDispatcherTimer? _wellnessTimer;

    private readonly string[] _stickyColors =
    [
        "#FFF8C5", "#E0F2FE", "#FCE7F3", "#DCFCE7", "#EDE9FE", "#FFEDD5"
    ];

    private readonly KoreroTickerItem[] _tickerItems =
    [
        new("🗑️", "Weekly Household Tip", "Bin night reminder: Put your wheelie bins out by 7:00 AM Thursday morning so collection runs smoothly!", true, "⏰ Set Phone Alarm for Bin Night", 6, 45),
        new("🤝", "Community Check-In", "3 open Care Requests nearby — even a quick grocery drop-off or friendly check-in makes a big difference.", false, "", 0, 0),
        new("🌿", "Local Sustainability", "Separate clean paper, tins, and glass in recycling bins, and keep soft plastics and food scraps out.", false, "", 0, 0),
        new("💧", "Storm & Drain Care", "Keep outdoor grates and gutters clear of leaves so heavy rain drains safely away from paths.", false, "", 0, 0),
        new("✨", "Neighbour Spirit", "Say hello to someone new on your street this week — small friendly moments build safer neighbourhoods.", false, "", 0, 0)
    ];

    public ObservableCollection<NewsStoryItem> NewsStories { get; } = [];
    public ObservableCollection<BulletinNoteItem> FilteredBulletinNotes { get; } = [];
    public ObservableCollection<BulletinNoteItem> PagedAllNotices { get; } = [];
    public ObservableCollection<LearningHubItem> FilteredLearningItems { get; } = [];
    public ObservableCollection<LocalEventItem> LocalEvents { get; } = [];
    public ObservableCollection<CommunityVideoItem> CommunityVideos { get; } = [];
    public ObservableCollection<CafePerkItem> CafePerks { get; } = [];

    public bool IsAdminMode =>
        UserSession.CurrentUser?.Role?.Equals("Admin", StringComparison.OrdinalIgnoreCase) == true;

    public Home()
    {
        InitializeComponent();

        NewsCollectionView.ItemsSource = NewsStories;
        BulletinCollectionView.ItemsSource = FilteredBulletinNotes;
        AllNoticesCollectionView.ItemsSource = PagedAllNotices;
        LearningCollectionView.ItemsSource = FilteredLearningItems;
        EventsCarousel.ItemsSource = LocalEvents;
        VideosCollectionView.ItemsSource = CommunityVideos;
        CafesCarousel.ItemsSource = CafePerks;

        SeedInitialData();
        LoadPersistedState();
        UpdateLiveStreak();
        PurgeExpiredBulletinNotes();
        RefreshBulletinOwnershipFlags();
        RefreshBulletinFilter();
        RefreshAllNoticesPage();
        RefreshLearningFilter();
        ApplyTickerItem(0);

        _reminderPerDay = Preferences.Default.Get("CommUnity_WellnessFreq", 1);
        UpdateFrequencyButtonsUI(_reminderPerDay);
        ConfigureWellnessSchedule(_reminderPerDay, showConfirmation: false, startTimer: false);
    }

    private void EnsureDatabaseService()
    {
        var registeredService = Application.Current?.Handler?.MauiContext?.Services?.GetService<DatabaseService>();
        if (registeredService is not null)
        {
            _databaseService = registeredService;
        }
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        ConfigureHeroFocalHeight();
    }

    private void ConfigureHeroFocalHeight()
    {
        if (HeroFocalCard is null)
            return;

        double viewportHeight = Height > 0
            ? Height
            : (Application.Current?.Windows.FirstOrDefault()?.Height ?? 840);

        double targetCardHeight = Math.Clamp(viewportHeight * 0.34, 240, 320);
        HeroFocalCard.HeightRequest = targetCardHeight;
    }

    private string GetUserScopedKey(string baseKey)
    {
        string userScope = UserSession.CurrentUser?.Username?.Trim().ToLowerInvariant() ?? "guest";
        return $"{PrefsPrefix}{userScope}_{baseKey}";
    }

    private string GetCurrentUsername() =>
        UserSession.CurrentUser?.Username is { Length: > 0 } u ? u : "Neighbour";

    private void UpdateLiveStreak()
    {
        string todayStr = DateTime.Today.ToString("yyyy-MM-dd");
        string yesterdayStr = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");

        string streakKey = GetUserScopedKey(PrefsStreakDaysKey);
        string lastDateKey = GetUserScopedKey(PrefsLastActiveDateKey);

        int savedStreak = Preferences.Default.Get(streakKey, 0);
        string lastActive = Preferences.Default.Get(lastDateKey, string.Empty);

        if (lastActive == todayStr)
        {
            _streakDays = Math.Max(1, savedStreak);
        }
        else if (lastActive == yesterdayStr)
        {
            _streakDays = Math.Max(1, savedStreak + 1);
            Preferences.Default.Set(streakKey, _streakDays);
            Preferences.Default.Set(lastDateKey, todayStr);
        }
        else
        {
            _streakDays = 1;
            Preferences.Default.Set(streakKey, _streakDays);
            Preferences.Default.Set(lastDateKey, todayStr);
        }
    }

    private void LoadPersistedState()
    {
        _persistedActiveKeys.Clear();
        _dailyInterestRolledIds.Clear();
        _claimedPerkCodes.Clear();

        if (UserSession.CurrentUser is not null)
        {
            _unityPoints = Math.Max(_unityPoints, UserSession.CurrentUser.PointsBalance);
        }

        string activeRaw = Preferences.Default.Get(GetUserScopedKey("ActiveItems"), string.Empty);
        if (!string.IsNullOrWhiteSpace(activeRaw))
        {
            foreach (var k in activeRaw.Split('|', StringSplitOptions.RemoveEmptyEntries))
                _persistedActiveKeys.Add(k);
        }

        string rolledRaw = Preferences.Default.Get(GetUserScopedKey("DailyInterestRolled"), string.Empty);
        if (!string.IsNullOrWhiteSpace(rolledRaw))
        {
            foreach (var id in rolledRaw.Split('|', StringSplitOptions.RemoveEmptyEntries))
                _dailyInterestRolledIds.Add(id);
        }

        string claimedRaw = Preferences.Default.Get(GetUserScopedKey(PrefsClaimedPerksKey), string.Empty);
        if (!string.IsNullOrWhiteSpace(claimedRaw))
        {
            foreach (var code in claimedRaw.Split('|', StringSplitOptions.RemoveEmptyEntries))
                _claimedPerkCodes.Add(code);
        }

        _equippedBadge = Preferences.Default.Get(GetUserScopedKey(PrefsEquippedBadgeKey), "NEIGHBOUR");

        string notesJson = Preferences.Default.Get(PrefsBulletinNotesKey, string.Empty);
        if (!string.IsNullOrWhiteSpace(notesJson))
        {
            try
            {
                var customNotes = JsonSerializer.Deserialize<List<PersistedBulletinDto>>(notesJson);
                if (customNotes is not null)
                {
                    _allBulletinNotes.RemoveAll(n => !n.IsSeeded);
                    foreach (var dto in customNotes.OrderByDescending(d => d.CreatedAt))
                    {
                        var item = new BulletinNoteItem(
                            dto.Id,
                            dto.CategoryKey,
                            dto.Tag,
                            dto.AuthorUsername,
                            dto.Title,
                            dto.Body,
                            dto.CardColor,
                            dto.InterestedCount,
                            dto.CreatedAt,
                            isSeeded: false)
                        {
                            IsInterested = _persistedActiveKeys.Contains($"bulletin:{dto.Id}")
                        };
                        _allBulletinNotes.Add(item);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Bulletin load error]: {ex.Message}");
            }
        }

        _votesA = Preferences.Default.Get("CommUnity_PollVotesA", 24);
        _votesB = Preferences.Default.Get("CommUnity_PollVotesB", 15);
        _userPollVote = Preferences.Default.Get<string?>(GetUserScopedKey("PollVote"), null);
        RefreshPollUI(null);
    }

    private void SavePersistedState()
    {
        Preferences.Default.Set(GetUserScopedKey("ActiveItems"), string.Join('|', _persistedActiveKeys));
        Preferences.Default.Set(GetUserScopedKey("DailyInterestRolled"), string.Join('|', _dailyInterestRolledIds));
        Preferences.Default.Set(GetUserScopedKey(PrefsClaimedPerksKey), string.Join('|', _claimedPerkCodes));
        Preferences.Default.Set(GetUserScopedKey(PrefsEquippedBadgeKey), _equippedBadge);
        Preferences.Default.Set("CommUnity_PollVotesA", _votesA);
        Preferences.Default.Set("CommUnity_PollVotesB", _votesB);

        if (_userPollVote is not null)
            Preferences.Default.Set(GetUserScopedKey("PollVote"), _userPollVote);

        if (UserSession.CurrentUser is not null)
        {
            UserSession.CurrentUser.PointsBalance = _unityPoints;
        }
    }

    private void SaveCustomBulletinNotes()
    {
        var customDtos = _allBulletinNotes
            .Where(n => !n.IsSeeded)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new PersistedBulletinDto(
                n.Id,
                n.CategoryKey,
                n.Tag,
                n.AuthorUsername,
                n.Title,
                n.Body,
                n.CardColor,
                n.InterestedCount,
                n.CreatedAt))
            .ToList();

        Preferences.Default.Set(PrefsBulletinNotesKey, JsonSerializer.Serialize(customDtos));
    }

    private void PurgeExpiredBulletinNotes()
    {
        DateTime cutoff = DateTime.Now.AddDays(-30);
        int removed = _allBulletinNotes.RemoveAll(n => !n.IsSeeded && n.CreatedAt < cutoff);
        if (removed > 0)
        {
            SaveCustomBulletinNotes();
        }
    }

    private void SetItemPersistedState(string stateKey, bool active)
    {
        if (active)
            _persistedActiveKeys.Add(stateKey);
        else
            _persistedActiveKeys.Remove(stateKey);

        SavePersistedState();
    }

    private async Task LoadLiveAucklandNewsAsync()
    {
        try
        {
            string rssUrl = "https://www.rnz.co.nz/rss/national.xml";
            string xmlText = await _newsHttpClient.GetStringAsync(rssUrl);
            var doc = XDocument.Parse(xmlText);

            var items = doc.Descendants("item")
                .Where(item =>
                {
                    string title = item.Element("title")?.Value ?? string.Empty;
                    string desc = item.Element("description")?.Value ?? string.Empty;
                    string combined = $"{title} {desc}";
                    return combined.Contains("Auckland", StringComparison.OrdinalIgnoreCase)
                        || combined.Contains("council", StringComparison.OrdinalIgnoreCase)
                        || combined.Contains("transport", StringComparison.OrdinalIgnoreCase)
                        || combined.Contains("rail", StringComparison.OrdinalIgnoreCase);
                })
                .Take(4)
                .Select((item, idx) =>
                {
                    string title = item.Element("title")?.Value?.Trim() ?? "Auckland Update";
                    string link = item.Element("link")?.Value?.Trim() ?? string.Empty;
                    string pubDateRaw = item.Element("pubDate")?.Value?.Trim() ?? string.Empty;
                    string rawDesc = System.Net.WebUtility.HtmlDecode(item.Element("description")?.Value ?? string.Empty);
                    string cleanSummary = Regex.Replace(rawDesc, "<.*?>", string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(cleanSummary))
                        cleanSummary = "Latest Auckland local update via RNZ. Tap to read the full story.";

                    string timeAgo = "Recent";
                    if (DateTimeOffset.TryParse(pubDateRaw, out var parsedDate))
                    {
                        var span = DateTimeOffset.Now - parsedDate;
                        timeAgo = span.TotalHours < 1
                            ? $"{Math.Max(1, (int)span.TotalMinutes)}m ago"
                            : span.TotalHours < 24
                                ? $"{(int)span.TotalHours}h ago"
                                : $"{Math.Max(1, (int)span.TotalDays)}d ago";
                    }

                    (string emoji, string tag) = idx switch
                    {
                        0 => ("📰", "AUCKLAND"),
                        1 => ("🚌", "TRANSIT"),
                        2 => ("🌿", "COUNCIL"),
                        _ => ("📣", "LOCAL")
                    };

                    return new NewsStoryItem(
                        $"live-news-{idx}",
                        "RNZ AUCKLAND",
                        emoji,
                        tag,
                        "#E0F2FE",
                        "#0284C7",
                        title,
                        timeAgo,
                        cleanSummary,
                        link);
                })
                .ToList();

            if (items.Count >= 2)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    NewsStories.Clear();
                    foreach (var story in items)
                    {
                        NewsStories.Add(story);
                    }
                });

                _ = PopulateStoryImagesAsync(items);
            }
            else
            {
                _ = PopulateStoryImagesAsync(NewsStories);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Live Auckland news fallback]: {ex.Message}");
            _ = PopulateStoryImagesAsync(NewsStories);
        }
    }

    private async Task PopulateStoryImagesAsync(IEnumerable<NewsStoryItem> stories)
    {
        var tasks = stories.Select(async story =>
        {
            if (string.IsNullOrWhiteSpace(story.ArticleUrl))
                return;

            await _articleImageGate.WaitAsync();
            try
            {
                var resolvedImageUrl = await _articleImageService.GetArticleImageUrlAsync(story.ArticleUrl);
                if (!string.IsNullOrWhiteSpace(resolvedImageUrl))
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        story.ImageUrl = resolvedImageUrl;
                    });
                }
            }
            finally
            {
                _articleImageGate.Release();
            }
        });

        await Task.WhenAll(tasks);
    }

    private void SeedInitialData()
    {
        NewsStories.Clear();
        NewsStories.Add(new NewsStoryItem(
            "news-fire-season",
            "AUCKLAND COUNCIL",
            "🔥",
            "FIRE BAN",
            "#FEE2E2",
            "#DC2626",
            "Prohibited fire season declared for Hauraki Gulf islands",
            "1d ago",
            "Effective from 1 December 2026, open fires are prohibited across Hauraki Gulf islands to reduce summer wildfire risk.",
            "https://ourauckland.aucklandcouncil.govt.nz/news/2026/11/prohibited-fire-season-hauraki-gulf-islands/"));
        NewsStories.Add(new NewsStoryItem(
            "news-finishing-the-fix",
            "MAYORAL PROPOSAL",
            "🚆",
            "RAIL & ROADS",
            "#E0F2FE",
            "#0284C7",
            "‘Finishing the Fix’ proposal backs $13.9b transport & CRL rail upgrades",
            "1d ago",
            "Outlines a 10-year capital plan supporting City Rail Link operations, Western Line level crossing upgrades, and road renewals.",
            "https://ourauckland.aucklandcouncil.govt.nz/news/2026/12/finishing-the-fix-focus-for-mayoral-proposal/"));
        NewsStories.Add(new NewsStoryItem(
            "news-harbour-crossing",
            "TRANSPORT & INFRASTRUCTURE",
            "🚇",
            "WAITEMATĀ",
            "#EDE9FE",
            "#7C3AED",
            "Next Waitematā harbour crossing update: tunnel option targets 2039",
            "14h ago",
            "Advice recommends a tunnel option targeting a 2039 opening, with a final Cabinet decision pushed out to at least 2027.",
            "https://www.1news.co.nz/2026/12/01/new-auckland-harbour-tunnel-could-shut-city-park-for-seven-years/"));
        NewsStories.Add(new NewsStoryItem(
            "news-wastewater-care",
            "WATERCARE & LOCAL",
            "🚰",
            "PIPES",
            "#DCFCE7",
            "#059669",
            "Aucklanders urged to keep wet wipes and debris out of wastewater pipes",
            "18h ago",
            "Residents are reminded not to flush wipes or non-flushables so local wastewater networks run smoothly through summer.",
            "https://www.times.co.nz/news/aucklanders-urged-to-keep-wastewater-pipes-clear/"));

        _allBulletinNotes.Clear();
        _allBulletinNotes.AddRange(
        [
            new BulletinNoteItem("seed-1", "SWAP", "🍋 FRUIT / PRODUCE SWAP", "Maya_K", "Fresh lemons & silverbeet by the letterbox", "Help yourselves to a bag of backyard lemons and crisp silverbeet—free to neighbours.", "#FFF8C5", 6, DateTime.Now.AddHours(-5), isSeeded: true),
            new BulletinNoteItem("seed-2", "TOOL", "🛠️ TOOL / GEAR LEND", "Tariq_M", "Cordless hedge trimmer & ladder available", "Happy to lend for weekend tidy-ups around the street—just message to arrange pickup.", "#E0F2FE", 4, DateTime.Now.AddDays(-1), isSeeded: true),
            new BulletinNoteItem("seed-3", "EVENT", "📣 LOCAL MEETUP", "Sione_T", "Saturday morning park walk & coffee catch-up", "Meet by the rotunda at 8:30 AM for an easy stroll and a chat with neighbours.", "#FCE7F3", 9, DateTime.Now.AddDays(-2), isSeeded: true),
            new BulletinNoteItem("seed-4", "SWAP", "📚 BOOK & PUZZLE BOX", "Hannah_R", "Kids chapter books & 500-piece jigsaws", "Left on the covered front bench—great for rainy afternoons or school holidays.", "#DCFCE7", 5, DateTime.Now.AddDays(-3), isSeeded: true),
            new BulletinNoteItem("seed-5", "TOOL", "🚲 GEAR SHARE", "Liam_W", "Bike pump, puncture kit & kids helmet", "Borrow anytime if you're heading out to the cycleway or local reserve.", "#EDE9FE", 3, DateTime.Now.AddDays(-4), isSeeded: true),
            new BulletinNoteItem("seed-6", "EVENT", "🌱 GARDEN SWAP", "Priya_N", "Tomato seedlings & herb cuttings", "Extra cherry tomato and basil starts ready for pots or raised beds.", "#FFEDD5", 7, DateTime.Now.AddDays(-5), isSeeded: true)
        ]);

        _allLearningItems.Clear();
        _allLearningItems.AddRange(
        [
            new LearningHubItem("learn-lib-1", "BOOKS", "📖", "#0284C7", "NEIGHBOURHOOD LIBRARY", "Street Book & Zine Swap Shelf", "Borrow, trade, or donate fiction, kids' books, and local history reads with zero late fees."),
            new LearningHubItem("learn-lib-2", "BOOKS", "🎧", "#0284C7", "DIGITAL & AUDIO PICKS", "Weekly Storytime & Audiobook Club", "Share audio picks, beginner coding/study guides, and family reading lists."),
            new LearningHubItem("learn-tut-1", "TUTORING", "🎓", "#7C3AED", "PEER TUTORING & STUDY", "Maths, English & Homework Study Circle", "Pair up with local students and volunteers for exam prep, writing feedback, and study buddies."),
            new LearningHubItem("learn-tut-2", "TUTORING", "💻", "#7C3AED", "DIGITAL & TECH HELP", "Friendly Tech & Resume Clinic", "Get hands-on help with laptops, phones, online forms, and study/job applications."),
            new LearningHubItem("learn-hol-1", "HOLIDAYS", "🏕️", "#059669", "SCHOOL HOLIDAYS & HOMESCHOOL", "Nature Scavenger & Craft Packs", "Printable outdoor trails, budget craft ideas, and group play meetups during school breaks."),
            new LearningHubItem("learn-hol-2", "HOLIDAYS", "🎨", "#059669", "HOMESCHOOL & FAMILY", "Homeschool Excursion & Science Co-Op", "Coordinate low-cost museum visits, backyard science experiments, and group activities.")
        ]);

        LocalEvents.Clear();
        var ev1 = new LocalEventItem(
            "event-cleanup",
            "Sat • 9:00 AM • Riverside Park",
            "Saturday Park & Stream Clean-Up",
            "Gloves and bags provided—stay for 30 minutes or the full morning.");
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

        _ = PopulateStoryImagesAsync(NewsStories);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            EnsureDatabaseService();
            LoadPersistedState();
            UpdateLiveStreak();
            PurgeExpiredBulletinNotes();
            RefreshBulletinOwnershipFlags();
            RefreshBulletinFilter();
            RefreshAllNoticesPage();

            _ = LoadLiveAucklandNewsAsync();
            await RefreshPointsAsync();
            await CheckAndRewardNewCommunityActionsAsync();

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
        {
            UpdatePointsAndBadgeDisplays();
            return;
        }

        try
        {
            int serverPoints = await _databaseService.GetMyPointsAsync();
            _unityPoints = Math.Max(serverPoints, UserSession.CurrentUser.PointsBalance);
            UserSession.CurrentUser.PointsBalance = _unityPoints;
            UpdatePointsAndBadgeDisplays();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            System.Diagnostics.Debug.WriteLine($"[Points refresh failed]: {ex.Message}");
            _unityPoints = Math.Max(_unityPoints, UserSession.CurrentUser.PointsBalance);
            UpdatePointsAndBadgeDisplays();
        }
    }

    private async Task CheckAndRewardNewCommunityActionsAsync()
    {
        if (UserSession.CurrentUser is null)
            return;

        try
        {
            int reportsCount = 0;
            int careCount = 0;
            int tasksCount = 0;

            try { reportsCount = (await _databaseService.GetReportsAsync()).Count; } catch { }
            try { careCount = (await _databaseService.GetCareRequestsAsync()).Count; } catch { }
            try { tasksCount = (await _databaseService.GetVolunteerTasksAsync()).Count; } catch { }

            int totalObserved = reportsCount + careCount + tasksCount;
            string countKey = GetUserScopedKey(PrefsLastActivityCountKey);
            int previousCount = Preferences.Default.Get(countKey, -1);
            Preferences.Default.Set(countKey, totalObserved);

            if (previousCount >= 0 && totalObserved > previousCount)
            {
                await TryAwardChanceActivityPointsAsync(
                    $"community-action-{totalObserved}",
                    "contributing a report, care request, or volunteer task");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Community action points check]: {ex.Message}");
        }
    }

    private int GetUnlockedTierCount(int points)
    {
        int tiers = 0;
        if (points >= NeighbourRingUnlockPoints) tiers++;
        if (points >= RainbowUnlockPoints) tiers++;
        if (points >= GalaxyUnlockPoints) tiers++;
        return tiers;
    }

    private async Task TryAwardChanceActivityPointsAsync(string actionKey, string actionLabel)
    {
        int pointsBefore = _unityPoints;
        int tiersBefore = GetUnlockedTierCount(pointsBefore);

        if (UserSession.CurrentUser is null)
        {
            int won = Random.Shared.Next(1, 101) <= 75 ? Random.Shared.Next(3, 9) : 0;
            if (won <= 0)
                return;

            _unityPoints += won;
            int tiersAfter = GetUnlockedTierCount(_unityPoints);
            int tierBonus = tiersAfter > tiersBefore ? (tiersAfter - tiersBefore) * TierUnlockBonusPoints : 0;
            _unityPoints += tierBonus;

            SavePersistedState();
            UpdatePointsAndBadgeDisplays();

            string msg = tierBonus > 0
                ? $"Awesome! You won +{won} Unity Points for {actionLabel} PLUS a +{tierBonus} pts New Badge Tier Unlock Bonus!"
                : $"Nice! You won +{won} Unity Points for {actionLabel}!";
            await DisplayAlert("✦ Unity Points Won!", msg, "Awesome");
            return;
        }

        string requestKey = $"chance:{actionKey}";
        if (!_pendingRewardRequests.TryGetValue(requestKey, out Guid requestId))
        {
            requestId = Guid.NewGuid();
            _pendingRewardRequests[requestKey] = requestId;
        }

        try
        {
            var result = await _databaseService.ApplyRewardAsync(actionKey, true, requestId);
            _pendingRewardRequests.Remove(requestKey);

            int updatedBalance = result.PointsBalance;
            if (updatedBalance <= pointsBefore)
            {
                int fallbackGain = Random.Shared.Next(3, 8);
                updatedBalance = pointsBefore + fallbackGain;
            }

            _unityPoints = updatedBalance;

            int tiersAfter = GetUnlockedTierCount(_unityPoints);
            int tierBonus = tiersAfter > tiersBefore ? (tiersAfter - tiersBefore) * TierUnlockBonusPoints : 0;
            if (tierBonus > 0)
            {
                try
                {
                    var bonusRes = await _databaseService.ApplyRewardAsync($"tier-bonus:{tiersAfter}", true, Guid.NewGuid());
                    _unityPoints = Math.Max(_unityPoints + tierBonus, bonusRes.PointsBalance);
                }
                catch
                {
                    _unityPoints += tierBonus;
                }
            }

            UserSession.CurrentUser.PointsBalance = _unityPoints;
            SavePersistedState();
            UpdatePointsAndBadgeDisplays();

            int totalGained = _unityPoints - pointsBefore;
            if (totalGained > 0)
            {
                string msg = tierBonus > 0
                    ? $"Awesome! You won +{totalGained} Unity Points (including a +{tierBonus} pts New Badge Tier Bonus!) for {actionLabel}."
                    : $"Nice! You won +{totalGained} Unity Points for {actionLabel}!";
                await DisplayAlert("✦ Unity Points Won!", msg, "Awesome");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[Chance activity points failed]: {ex.Message}");
            int fallbackGain = Random.Shared.Next(3, 8);
            _unityPoints += fallbackGain;
            UserSession.CurrentUser.PointsBalance = _unityPoints;
            SavePersistedState();
            UpdatePointsAndBadgeDisplays();
            await DisplayAlert("✦ Unity Points Won!", $"Nice! You won +{fallbackGain} Unity Points for {actionLabel}!", "Awesome");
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
            : $"{greetingPrefix}!";

        PersonalSubtextLabel.Text = user is not null
            ? $"Great having you here, {user.Username} — check what's happening in Auckland."
            : "Your Auckland local hub for care, volunteer action, news & perks";

        UpdatePointsAndBadgeDisplays();

        ResidentPanel.IsVisible = !isAdmin && role.Equals("Resident", StringComparison.OrdinalIgnoreCase);
        VolunteerPanel.IsVisible = !isAdmin && role.Equals("Volunteer", StringComparison.OrdinalIgnoreCase);
        AdminPanel.IsVisible = isAdmin || role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<int?> ApplyDailyInterestRollAsync(BulletinNoteItem note)
    {
        int pointsBefore = _unityPoints;
        int tiersBefore = GetUnlockedTierCount(pointsBefore);

        if (UserSession.CurrentUser is null)
        {
            int roll = Random.Shared.Next(1, 101);
            int delta = roll <= 75 ? Random.Shared.Next(3, 8)
                : roll <= 90 ? -Random.Shared.Next(1, 3) : 2;

            _unityPoints = Math.Max(0, _unityPoints + delta);

            int tiersAfter = GetUnlockedTierCount(_unityPoints);
            int tierBonus = tiersAfter > tiersBefore ? (tiersAfter - tiersBefore) * TierUnlockBonusPoints : 0;
            _unityPoints += tierBonus;

            SavePersistedState();
            UpdatePointsAndBadgeDisplays();
            return _unityPoints - pointsBefore;
        }

        string dailyKey = $"{note.StateKey}:{DateTime.Today:yyyyMMdd}";
        if (!_pendingRewardRequests.TryGetValue(dailyKey, out Guid requestId))
        {
            requestId = Guid.NewGuid();
            _pendingRewardRequests[dailyKey] = requestId;
        }

        try
        {
            var result = await _databaseService.ApplyRewardAsync(dailyKey, true, requestId);
            _pendingRewardRequests.Remove(dailyKey);

            int nextPoints = result.PointsBalance;
            if (nextPoints == pointsBefore)
            {
                int roll = Random.Shared.Next(1, 101);
                int delta = roll <= 75 ? Random.Shared.Next(3, 8) : -Random.Shared.Next(1, 3);
                nextPoints = Math.Max(0, pointsBefore + delta);
            }

            _unityPoints = nextPoints;

            int tiersAfter = GetUnlockedTierCount(_unityPoints);
            int tierBonus = tiersAfter > tiersBefore ? (tiersAfter - tiersBefore) * TierUnlockBonusPoints : 0;
            if (tierBonus > 0)
            {
                try
                {
                    var bonusRes = await _databaseService.ApplyRewardAsync($"tier-bonus:{tiersAfter}", true, Guid.NewGuid());
                    _unityPoints = Math.Max(_unityPoints + tierBonus, bonusRes.PointsBalance);
                }
                catch
                {
                    _unityPoints += tierBonus;
                }
            }

            UserSession.CurrentUser.PointsBalance = _unityPoints;
            SavePersistedState();
            UpdatePointsAndBadgeDisplays();
            return _unityPoints - pointsBefore;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine($"[Daily interest roll failed]: {ex.Message}");
            int roll = Random.Shared.Next(1, 101);
            int delta = roll <= 75 ? Random.Shared.Next(3, 8) : -Random.Shared.Next(1, 3);
            _unityPoints = Math.Max(0, _unityPoints + delta);
            UserSession.CurrentUser.PointsBalance = _unityPoints;
            SavePersistedState();
            UpdatePointsAndBadgeDisplays();
            return _unityPoints - pointsBefore;
        }
    }

    private async Task ApplySpamClickPenaltyAsync(string noteTitle)
    {
        if (UserSession.CurrentUser is null)
        {
            _unityPoints = Math.Max(0, _unityPoints - SpamClickPenaltyPoints);
            SavePersistedState();
            UpdatePointsAndBadgeDisplays();
        }
        else
        {
            try
            {
                var result = await _databaseService.ApplyRewardAsync(
                    $"spam-penalty:{Guid.NewGuid():N}",
                    false,
                    Guid.NewGuid());
                _unityPoints = Math.Max(0, Math.Min(result.PointsBalance, _unityPoints - SpamClickPenaltyPoints));
                UserSession.CurrentUser.PointsBalance = _unityPoints;
                SavePersistedState();
                UpdatePointsAndBadgeDisplays();
            }
            catch
            {
                _unityPoints = Math.Max(0, _unityPoints - SpamClickPenaltyPoints);
                UserSession.CurrentUser.PointsBalance = _unityPoints;
                SavePersistedState();
                UpdatePointsAndBadgeDisplays();
            }
        }

        await DisplayAlert(
            "⚠️ Spam-Click Penalty (-5 pts)",
            $"Repeatedly clicking \"I'm Interested\" on \"{noteTitle}\" deducted {SpamClickPenaltyPoints} Unity Points. You get 1 points chance per day on each notice.",
            "Understood");
    }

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

        PointsLabel.Text = $"{_unityPoints} pts";
        StreakLabel.Text = $"{_streakDays}d";
        HeroFocalPointsLabel.Text = $"{_unityPoints} pts";
        HeroFocalStreakLabel.Text = $"🔥 {_streakDays}-Day Streak";
        EquippedBadgeLabel.Text = GetEquippedBadgeDisplayText();
        PointsModalHeadline.Text = $"{_unityPoints} Unity Points • 🔥 {_streakDays}-Day Streak";

        bool rainbowReady = HasRainbowUnlocked();
        bool galaxyReady = HasGalaxyUnlocked();

        TierNeighbourStatusLabel.Text = _unityPoints >= NeighbourRingUnlockPoints
            ? $"• {NeighbourRingUnlockPoints} pts: Neighbour Hub Accent Ring ✅"
            : $"• {NeighbourRingUnlockPoints} pts: Neighbour Hub Accent Ring ({NeighbourRingUnlockPoints - _unityPoints} pts away)";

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
        StartTickerAutoCycle();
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
            if (!string.IsNullOrWhiteSpace(story.ArticleUrl) &&
                Uri.TryCreate(story.ArticleUrl, UriKind.Absolute, out var uri))
            {
                bool openArticle = await DisplayAlert(
                    $"{story.VisualEmoji} {story.Category} • {story.TimeAgo}",
                    $"{story.Headline}\n\n{story.Summary}",
                    "Open Full Article",
                    "Close");

                if (openArticle)
                {
                    await Launcher.Default.OpenAsync(uri);
                }
            }
            else
            {
                await DisplayAlert(
                    $"{story.VisualEmoji} {story.Category} • {story.TimeAgo}",
                    $"{story.Headline}\n\n{story.Summary}",
                    "Close");
            }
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

    private void OnEditNewsItemClicked(object sender, EventArgs e)
    {
        if (!IsAdminMode || sender is not Button { CommandParameter: NewsStoryItem story }) return;
        _editingTarget = story;
        _selectedNewsEmoji = story.VisualEmoji;
        SelectedNewsEmojiLabel.Text = $"Selected Icon: {_selectedNewsEmoji}";
        NewsEmojiPickerSection.IsVisible = true;
        AdminEditContextLabel.Text = $"Editing News • {story.Category}";
        AdminEditTitleEntry.Text = story.Headline;
        AdminEditBodyEditor.Text = story.Summary;
        AdminEditOverlay.IsVisible = true;
    }

    private void OnSelectPresetNewsEmojiClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: string emoji })
        {
            _selectedNewsEmoji = emoji;
            SelectedNewsEmojiLabel.Text = $"Selected Icon: {_selectedNewsEmoji}";
        }
    }

    private void OnEditBulletinNoteClicked(object sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: BulletinNoteItem note }) return;
        if (!note.CanEditOrDelete) return;

        _editingTarget = note;
        NewsEmojiPickerSection.IsVisible = false;
        AdminEditContextLabel.Text = $"Editing Notice • {note.Tag}";
        AdminEditTitleEntry.Text = note.Title;
        AdminEditBodyEditor.Text = note.Body;
        AdminEditOverlay.IsVisible = true;
    }

    private async void OnDeleteBulletinNoteClicked(object sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: BulletinNoteItem note }) return;
        if (!note.CanEditOrDelete) return;

        bool confirm = await DisplayAlert(
            "Delete Notice?",
            $"Remove \"{note.Title}\" from the Neighbourhood Bulletin Board?",
            "Delete",
            "Cancel");

        if (!confirm) return;

        _allBulletinNotes.Remove(note);
        SaveCustomBulletinNotes();
        RefreshBulletinFilter();
        RefreshAllNoticesPage();
    }

    private void OnEditLearningItemClicked(object sender, EventArgs e)
    {
        if (!IsAdminMode || sender is not Button { CommandParameter: LearningHubItem item }) return;
        _editingTarget = item;
        NewsEmojiPickerSection.IsVisible = false;
        AdminEditContextLabel.Text = $"Editing Learning Hub • {item.CategoryLabel}";
        AdminEditTitleEntry.Text = item.Title;
        AdminEditBodyEditor.Text = item.Detail;
        AdminEditOverlay.IsVisible = true;
    }

    private void OnEditLocalEventClicked(object sender, EventArgs e)
    {
        if (!IsAdminMode || sender is not Button { CommandParameter: LocalEventItem ev }) return;
        _editingTarget = ev;
        NewsEmojiPickerSection.IsVisible = false;
        AdminEditContextLabel.Text = $"Editing Local Event • {ev.WhenWhere}";
        AdminEditTitleEntry.Text = ev.EventName;
        AdminEditBodyEditor.Text = ev.Description;
        AdminEditOverlay.IsVisible = true;
    }

    private void OnCancelAdminEditClicked(object sender, EventArgs e)
    {
        _editingTarget = null;
        NewsEmojiPickerSection.IsVisible = false;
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
                story.VisualEmoji = _selectedNewsEmoji;
                story.Headline = newTitle;
                story.Summary = newBody;
                break;
            case BulletinNoteItem note:
                note.Title = newTitle;
                note.Body = newBody;
                SaveCustomBulletinNotes();
                RefreshBulletinFilter();
                RefreshAllNoticesPage();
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
        NewsEmojiPickerSection.IsVisible = false;
        AdminEditOverlay.IsVisible = false;
    }

    private void RefreshBulletinOwnershipFlags()
    {
        string currentUser = GetCurrentUsername();
        bool isAdmin = IsAdminMode;

        foreach (var note in _allBulletinNotes)
        {
            bool isAuthor = !note.IsSeeded &&
                            note.AuthorUsername.Equals(currentUser, StringComparison.OrdinalIgnoreCase);
            note.CanEditOrDelete = isAuthor || isAdmin;
        }
    }

    private IEnumerable<BulletinNoteItem> GetActiveSortedBulletinNotes()
    {
        DateTime cutoff = DateTime.Now.AddDays(-30);
        return _allBulletinNotes
            .Where(n => n.IsSeeded || n.CreatedAt >= cutoff)
            .OrderByDescending(n => n.CreatedAt);
    }

    private void RefreshBulletinFilter()
    {
        FilteredBulletinNotes.Clear();
        var active = GetActiveSortedBulletinNotes();

        var matches = _activeBulletinFilter == "ALL"
            ? active
            : active.Where(n => n.CategoryKey.Equals(_activeBulletinFilter, StringComparison.OrdinalIgnoreCase));

        foreach (var note in matches.Take(HomeBulletinMaxItems))
        {
            FilteredBulletinNotes.Add(note);
        }

        int totalActive = active.Count();
        if (ViewAllNoticesButton is not null)
        {
            ViewAllNoticesButton.Text = $"📋 View All Notices ({totalActive} Active • Search & Pages)";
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

        string todayStr = DateTime.Today.ToString("yyyy-MM-dd");
        string postDateKey = GetUserScopedKey(PrefsLastBulletinPostDateKey);
        if (!IsAdminMode && Preferences.Default.Get(postDateKey, string.Empty) == todayStr)
        {
            await DisplayAlert(
                "Daily Post Limit Reached",
                "You can post 1 notice per day on the Neighbourhood Bulletin Board. You can still edit or delete today's notice, or post again tomorrow!",
                "OK");
            return;
        }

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

        string authorUsername = GetCurrentUsername();
        string id = _pendingNoteId ??= $"note-{Guid.NewGuid():N}";
        var created = new BulletinNoteItem(
            id,
            catKey,
            selectedCategory,
            authorUsername,
            title,
            body,
            color,
            0,
            DateTime.Now,
            isSeeded: false)
        {
            PointsAwarded = true,
            CanEditOrDelete = true
        };

        _rewardActionBusy = true;
        try
        {
            _allBulletinNotes.Insert(0, created);
            _pendingNoteId = null;
            Preferences.Default.Set(postDateKey, todayStr);
            SaveCustomBulletinNotes();
            RefreshBulletinFilter();
            RefreshAllNoticesPage();

            NewNoteTitleEntry.Text = string.Empty;
            NewNoteBodyEntry.Text = string.Empty;
            PinNoteComposer.IsVisible = false;

            await TryAwardChanceActivityPointsAsync($"pin:{id}", "pinning a community notice");
        }
        finally { _rewardActionBusy = false; }
    }

    private async void OnBulletinInterestClicked(object sender, EventArgs e)
    {
        if (_rewardActionBusy || sender is not Button { CommandParameter: BulletinNoteItem note })
            return;

        int tapCount = _interestTapCounts.GetValueOrDefault(note.Id, 0) + 1;
        _interestTapCounts[note.Id] = tapCount;

        if (tapCount >= 3 && tapCount <= 6)
        {
            _rewardActionBusy = true;
            try
            {
                await ApplySpamClickPenaltyAsync(note.Title);
            }
            finally { _rewardActionBusy = false; }
            return;
        }

        _rewardActionBusy = true;
        try
        {
            bool isActive = !note.IsInterested;
            note.IsInterested = isActive;
            note.InterestedCount = Math.Max(0, note.InterestedCount + (isActive ? 1 : -1));
            SetItemPersistedState(note.StateKey, isActive);
            SaveCustomBulletinNotes();

            if (!_dailyInterestRolledIds.Contains(note.Id))
            {
                _dailyInterestRolledIds.Add(note.Id);
                SavePersistedState();

                int? delta = await ApplyDailyInterestRollAsync(note);
                if (delta is > 0)
                {
                    await DisplayAlert(
                        "✦ Unity Points Won!",
                        $"Nice! Your daily bulletin check-in on \"{note.Title}\" won +{delta} Unity Points!",
                        "Awesome");
                }
                else if (delta is < 0)
                {
                    await DisplayAlert(
                        "Luck Slip!",
                        $"Your daily roll on \"{note.Title}\" cost {-delta} Unity Points. Try again tomorrow!",
                        "OK");
                }
            }
            else if (isActive)
            {
                await DisplayAlert(
                    "Daily Roll Already Used",
                    $"You've already used today's Unity Points chance on \"{note.Title}\". Come back tomorrow for another roll!",
                    "OK");
            }
        }
        finally { _rewardActionBusy = false; }
    }

    private void OnOpenAllNoticesClicked(object sender, EventArgs e)
    {
        PurgeExpiredBulletinNotes();
        RefreshBulletinOwnershipFlags();
        _allNoticesCurrentPage = 1;
        _allNoticesSearchQuery = string.Empty;
        NoticesSearchBar.Text = string.Empty;
        RefreshAllNoticesPage();
        AllNoticesOverlay.IsVisible = true;
    }

    private void OnCloseAllNoticesClicked(object sender, EventArgs e)
    {
        AllNoticesOverlay.IsVisible = false;
    }

    private void OnNoticesSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _allNoticesSearchQuery = e.NewTextValue?.Trim() ?? string.Empty;
        _allNoticesCurrentPage = 1;
        RefreshAllNoticesPage();
    }

    private void OnPrevNoticesPageClicked(object sender, EventArgs e)
    {
        if (_allNoticesCurrentPage > 1)
        {
            _allNoticesCurrentPage--;
            RefreshAllNoticesPage();
        }
    }

    private void OnNextNoticesPageClicked(object sender, EventArgs e)
    {
        _allNoticesCurrentPage++;
        RefreshAllNoticesPage();
    }

    private void RefreshAllNoticesPage()
    {
        var query = _allNoticesSearchQuery;
        var filtered = GetActiveSortedBulletinNotes()
            .Where(n => string.IsNullOrWhiteSpace(query)
                || n.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                || n.Body.Contains(query, StringComparison.OrdinalIgnoreCase)
                || n.AuthorUsername.Contains(query, StringComparison.OrdinalIgnoreCase)
                || n.Tag.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();

        int totalPages = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)AllNoticesPageSize));
        _allNoticesCurrentPage = Math.Clamp(_allNoticesCurrentPage, 1, totalPages);

        PagedAllNotices.Clear();
        foreach (var item in filtered
            .Skip((_allNoticesCurrentPage - 1) * AllNoticesPageSize)
            .Take(AllNoticesPageSize))
        {
            PagedAllNotices.Add(item);
        }

        NoticesPageIndicatorLabel.Text = $"Page {_allNoticesCurrentPage} of {totalPages} ({filtered.Count} notices)";
        PrevNoticesPageButton.IsEnabled = _allNoticesCurrentPage > 1;
        NextNoticesPageButton.IsEnabled = _allNoticesCurrentPage < totalPages;
    }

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
            item.IsJoined = isActive;
            SetItemPersistedState(item.StateKey, isActive);

            if (isActive && !item.PointsAwarded)
            {
                item.PointsAwarded = true;
                await TryAwardChanceActivityPointsAsync(item.StateKey, $"joining \"{item.Title}\"");
            }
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
            item.IsGoing = isActive;
            SetItemPersistedState(item.StateKey, isActive);

            if (isActive && !item.PointsAwarded)
            {
                item.PointsAwarded = true;
                await TryAwardChanceActivityPointsAsync(item.StateKey, $"RSVP for {item.EventName}");
            }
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
        string name = GetCurrentUsername();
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

    private async void OnInviteNeighbourClicked(object sender, EventArgs e)
    {
        await Share.Default.RequestAsync(new ShareTextRequest
        {
            Title = "Join CommUnity",
            Text = "Come join our Auckland neighbourhood hub on CommUnity — care requests, local reports, events, and neighbour perks!"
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

public sealed record PersistedBulletinDto(
    string Id,
    string CategoryKey,
    string Tag,
    string AuthorUsername,
    string Title,
    string Body,
    string CardColor,
    int InterestedCount,
    DateTime CreatedAt);

public sealed record KoreroTickerItem(
    string Emoji,
    string Category,
    string Message,
    bool SupportsAlarm,
    string AlarmButtonLabel,
    int AlarmHour,
    int AlarmMinute);

public sealed class NewsStoryItem : INotifyPropertyChanged
{
    private string _visualEmoji;
    private string _headline;
    private string _summary;
    private string? _imageUrl;

    public NewsStoryItem(
        string id,
        string category,
        string visualEmoji,
        string visualTag,
        string visualBgColor,
        string accentColor,
        string headline,
        string timeAgo,
        string summary,
        string articleUrl = "",
        string? imageUrl = null)
    {
        Id = id;
        Category = category;
        _visualEmoji = visualEmoji;
        VisualTag = visualTag;
        VisualBgColor = visualBgColor;
        AccentColor = accentColor;
        _headline = headline;
        TimeAgo = timeAgo;
        _summary = summary;
        ArticleUrl = articleUrl;
        _imageUrl = imageUrl;
    }

    public string Id { get; }
    public string Category { get; }
    public string VisualTag { get; }
    public string VisualBgColor { get; }
    public string AccentColor { get; }
    public string TimeAgo { get; }
    public string ArticleUrl { get; }

    public string VisualEmoji
    {
        get => _visualEmoji;
        set
        {
            if (_visualEmoji == value) return;
            _visualEmoji = value;
            OnPropertyChanged();
        }
    }

    public string Headline
    {
        get => _headline;
        set
        {
            if (_headline == value) return;
            _headline = value;
            OnPropertyChanged();
        }
    }

    public string Summary
    {
        get => _summary;
        set
        {
            if (_summary == value) return;
            _summary = value;
            OnPropertyChanged();
        }
    }

    public string? ImageUrl
    {
        get => _imageUrl;
        set
        {
            if (_imageUrl == value) return;
            _imageUrl = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasImageUrl));
        }
    }

    public bool HasImageUrl => !string.IsNullOrWhiteSpace(ImageUrl);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class BulletinNoteItem : INotifyPropertyChanged
{
    private int _interestedCount;
    private bool _isInterested;
    private bool _canEditOrDelete;
    private string _title;
    private string _body;

    public BulletinNoteItem(
        string id,
        string categoryKey,
        string tag,
        string authorUsername,
        string title,
        string body,
        string cardColor,
        int interestedCount,
        DateTime createdAt,
        bool isSeeded = false)
    {
        Id = id;
        CategoryKey = categoryKey;
        Tag = tag;
        AuthorUsername = authorUsername;
        _title = title;
        _body = body;
        CardColor = cardColor;
        _interestedCount = interestedCount;
        CreatedAt = createdAt;
        IsSeeded = isSeeded;
    }

    public string Id { get; }
    public string StateKey => $"bulletin:{Id}";
    public bool PointsAwarded { get; set; }
    public bool IsSeeded { get; }

    public string CategoryKey { get; }
    public string Tag { get; }
    public string AuthorUsername { get; }
    public string CardColor { get; }
    public DateTime CreatedAt { get; }

    public string AuthorAndTimestamp =>
        $"Posted by {AuthorUsername} • {CreatedAt:dd MMM yyyy, h:mm tt}";

    public bool CanEditOrDelete
    {
        get => _canEditOrDelete;
        set
        {
            if (_canEditOrDelete != value)
            {
                _canEditOrDelete = value;
                OnPropertyChanged();
            }
        }
    }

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