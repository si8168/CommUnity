using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Graphics;
using CommUnity.Controls;

namespace CommUnity.Views;

public partial class AboutPage : ContentPage
{
    private const string EntranceAnimation = "AboutEntrance";
    private const string NameShineAnimation = "AboutNameShine";
    private readonly DatabaseService _databaseService;
    private readonly EntranceDrawable _entranceDrawable = new();
    private readonly NameShine[] _nameShines;
    private bool _isOnScreen;
    private int _entranceRequest;

    public AboutPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
        EntranceEffect.Drawable = _entranceDrawable;
        _nameShines =
        [
            new(SeanoaCredit, Color.FromArgb("#EC3E52")),
            new(AlexCredit, Color.FromArgb("#2B8FFA")),
            new(JoshuaCredit, Color.FromArgb("#1CB16B"))
        ];

        var migrations = ClientDatabaseMigration.Ids.Split('|', StringSplitOptions.RemoveEmptyEntries);
        ClientVersionLabel.Text = $"Client Version: {migrations.Length}";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isOnScreen = true;
        _entranceRequest++;
        ResetNameShine();
        if (AnimationsDisabled())
            ShowFinalState();
        else
            ShowOpeningFrame();
        Shell.Current.Navigated += OnShellNavigated;

        ServerVersionLabel.Text = "Server Version: Checking...";

        try
        {
            var version = await _databaseService.GetServerVersionAsync();
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                ServerVersionLabel.Text = $"Server Version: {version ?? "Unavailable"}";
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[AboutPage server version check failed]: {ex.Message}");
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                ServerVersionLabel.Text = "Server Version: Unavailable";
            });
        }
    }

    protected override void OnDisappearing()
    {
        _isOnScreen = false;
        _entranceRequest++;
        Shell.Current.Navigated -= OnShellNavigated;
        LogoHost.SizeChanged -= OnEntranceLayoutChanged;
        EntranceEffect.SizeChanged -= OnEntranceLayoutChanged;
        this.AbortAnimation(EntranceAnimation);
        StopNameShine();
        ShowFinalState();
        base.OnDisappearing();
    }

    private void OnLogoTapped(object sender, TappedEventArgs e)
    {
        if (_isOnScreen)
        {
            _entranceRequest++;
            StartEntrance();
        }
    }

    private void OnShellNavigated(object? sender, ShellNavigatedEventArgs e)
    {
        if (!ReferenceEquals(Shell.Current.CurrentPage, this))
            return;

        var request = ++_entranceRequest;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(250), () =>
        {
            if (request == _entranceRequest && _isOnScreen &&
                ReferenceEquals(Shell.Current.CurrentPage, this))
                StartEntrance();
        });
    }

    private void StartEntrance()
    {
        this.AbortAnimation(EntranceAnimation);
        StopNameShine();
        LogoHost.SizeChanged -= OnEntranceLayoutChanged;
        EntranceEffect.SizeChanged -= OnEntranceLayoutChanged;

        if (AnimationsDisabled())
        {
            ShowFinalState();
            return;
        }

        if (LogoHost.Width <= 0 || EntranceEffect.Width <= 0)
        {
            LogoHost.SizeChanged += OnEntranceLayoutChanged;
            EntranceEffect.SizeChanged += OnEntranceLayoutChanged;
            return;
        }

        var centerX = LogoHost.Width / 2;
        var centerY = LogoHost.Height / 2;
        for (VisualElement? element = LogoHost; element is not null && element != RootGrid;
             element = element.Parent as VisualElement)
        {
            centerX += element.X;
            centerY += element.Y;
        }

        _entranceDrawable.CenterX = (float)(centerX - EntranceEffect.X);
        _entranceDrawable.CenterY = (float)(centerY - EntranceEffect.Y);
        _entranceDrawable.SparkleColor = ThemeColor("ThemeSparkleColor", Colors.SkyBlue);
        _entranceDrawable.ConnectSparkles = ThemeFlag("ThemeSparklesVisible");
        EntranceEffect.Opacity = 0;
        EntranceEffect.Invalidate();
        EntranceRing.TranslationX = centerX - 30;
        EntranceRing.TranslationY = centerY - 30;
        EntranceRing.Scale = 0.8;
        EntranceRing.Opacity = 0;

        ShowOpeningFrame();

        var animation = new Animation();
        animation.Add(0, 0.38, new Animation(value => LogoCircle.TranslationX = value, -16, 0, Easing.SinInOut));
        animation.Add(0, 0.38, new Animation(value => LogoLink.TranslationX = value, 16, 0, Easing.SinInOut));
        animation.Add(0.39, 0.41, new Animation(value =>
        {
            if (value < 0.5)
                return;

            LogoCircle.Opacity = LogoLink.Opacity = 0;
            CompleteLogo.Opacity = 1;
        }));
        animation.Add(0.36, 0.60, new Animation(value => BrandTitle.Opacity = value, 0, 1, Easing.CubicOut));
        animation.Add(0.44, 0.65, new Animation(value => CapstoneLabel.Opacity = value, 0, 1, Easing.CubicOut));
        animation.Add(0.46, 0.92, new Animation(value =>
        {
            var fade = Math.Sin(Math.PI * value);
            EntranceRing.Scale = 0.8 + 2.5 * value;
            EntranceRing.Opacity = 0.45 * fade;
            EntranceEffect.Opacity = _entranceDrawable.ConnectSparkles ? fade : 0;
        }, 0, 1, Easing.SinInOut));
        animation.Add(0.52, 0.77, new Animation(value => MissionStatement.Opacity = value, 0, 1, Easing.CubicOut));
        animation.Add(0.70, 0.96, new Animation(value => TeamCredits.Opacity = value, 0, 1, Easing.CubicOut));
        animation.Commit(this, EntranceAnimation, rate: 16, length: 1800,
            finished: (_, cancelled) =>
            {
                if (cancelled)
                    return;

                ShowFinalState();
                StartNameShine();
            });
    }

    private void StartNameShine()
    {
        if (!_isOnScreen || AnimationsDisabled())
            return;

        new Animation(UpdateNameShine, 0, 1).Commit(this, NameShineAnimation,
            rate: 33, length: 1800, easing: Easing.Linear,
            finished: (_, _) => ResetNameShine());
    }

    private void StopNameShine()
    {
        this.AbortAnimation(NameShineAnimation);
        ResetNameShine();
    }

    private void ResetNameShine()
    {
        foreach (var shine in _nameShines)
            shine.Reset();
    }

    private void UpdateNameShine(double cycle)
    {
        for (var index = 0; index < _nameShines.Length; index++)
            _nameShines[index].Apply((cycle - index * 0.29) / 0.255);
    }

    private void ShowOpeningFrame()
    {
        CompleteLogo.Opacity = 0;
        LogoCircle.Opacity = 1;
        LogoLink.Opacity = 1;
        LogoCircle.TranslationX = -16;
        LogoLink.TranslationX = 16;
        BrandTitle.Opacity = 0;
        CapstoneLabel.Opacity = 0;
        MissionStatement.Opacity = 0;
        TeamCredits.Opacity = 0;
    }

    private void OnEntranceLayoutChanged(object? sender, EventArgs e)
    {
        if (!_isOnScreen || LogoHost.Width <= 0 || EntranceEffect.Width <= 0)
            return;

        LogoHost.SizeChanged -= OnEntranceLayoutChanged;
        EntranceEffect.SizeChanged -= OnEntranceLayoutChanged;
        StartEntrance();
    }

    private void ShowFinalState()
    {
        CompleteLogo.Opacity = 1;
        LogoCircle.Opacity = LogoLink.Opacity = 0;
        LogoCircle.TranslationX = LogoLink.TranslationX = 0;
        BrandTitle.Opacity = CapstoneLabel.Opacity = 1;
        MissionStatement.Opacity = TeamCredits.Opacity = 1;
        EntranceRing.Opacity = 0;
        EntranceEffect.Opacity = 0;
    }

    private static Color ThemeColor(string key, Color fallback) =>
        Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
            ? color : fallback;

    private static bool ThemeFlag(string key) =>
        Application.Current?.Resources.TryGetValue(key, out var value) == true && value is true;

    private static bool AnimationsDisabled()
    {
#if ANDROID
        return Android.Provider.Settings.Global.GetFloat(
            Platform.AppContext.ContentResolver,
            Android.Provider.Settings.Global.AnimatorDurationScale, 1f) == 0f;
#elif IOS || MACCATALYST
        return UIKit.UIAccessibility.IsReduceMotionEnabled;
#elif WINDOWS
        return !new Windows.UI.ViewManagement.UISettings().AnimationsEnabled;
#else
        return false;
#endif
    }

    private sealed class NameShine
    {
        private readonly Label _label;
        private readonly Span[] _letters;
        private readonly Color _accent;
        private Color _lastBase;
        private bool _active;

        public NameShine(Label label, Color accent)
        {
            _label = label;
            _accent = accent;
            var text = label.Text;
            var separator = text.IndexOf(" - ", StringComparison.Ordinal);
            if (separator < 0)
                separator = text.Length;
            var name = text[..separator];
            var formatted = new FormattedString();
            _letters = new Span[name.Length];

            for (var index = 0; index < name.Length; index++)
            {
                var letter = CreateSpan(label, name[index].ToString());
                _letters[index] = letter;
                formatted.Spans.Add(letter);
            }

            var role = CreateSpan(label, text[separator..]);
            role.SetDynamicResource(Span.TextColorProperty, "ThemeTextColor");
            formatted.Spans.Add(role);
            label.FormattedText = formatted;
            Reset();
        }

        public void Apply(double progress)
        {
            if (progress is < 0 or > 1)
            {
                if (_active || !_lastBase.Equals(_label.TextColor))
                    Reset();
                return;
            }

            _active = true;
            var baseColor = _label.TextColor;
            var center = -0.3 + progress * 1.6;
            var pale = Mix(_accent, Colors.White, 0.9);
            var burst = 0.65 * Math.Exp(-0.5 * Math.Pow((progress - 0.78) / 0.1, 2));
            for (var index = 0; index < _letters.Length; index++)
            {
                var position = (index + 0.5) / _letters.Length;
                var distance = position - center;
                var colorWash = Math.Max(burst,
                    0.98 * Math.Exp(-0.5 * Math.Pow(distance / 0.36, 2)));
                var glint = Math.Min(0.9,
                    0.88 * Math.Exp(-0.5 * Math.Pow(distance / 0.12, 2)) +
                    0.26 * Math.Exp(-0.5 * Math.Pow((distance + 0.17) / 0.07, 2)));
                _letters[index].TextColor = Mix(Mix(baseColor, _accent, colorWash), pale, glint);
            }
        }

        public void Reset()
        {
            _active = false;
            _lastBase = _label.TextColor;
            foreach (var letter in _letters)
                letter.TextColor = _lastBase;
        }

        private static Span CreateSpan(Label label, string text) => new()
        {
            Text = text,
            FontSize = label.FontSize,
            FontAttributes = label.FontAttributes,
            FontFamily = label.FontFamily
        };

        private static Color Mix(Color from, Color to, double amount) => new(
            (float)(from.Red + (to.Red - from.Red) * amount),
            (float)(from.Green + (to.Green - from.Green) * amount),
            (float)(from.Blue + (to.Blue - from.Blue) * amount),
            (float)(from.Alpha + (to.Alpha - from.Alpha) * amount));
    }

    private sealed class EntranceDrawable : IDrawable
    {
        private static readonly int[] ConnectedStars = [0, 1, 2, 3, 4, 5];

        public float CenterX { get; set; }
        public float CenterY { get; set; }
        public Color SparkleColor { get; set; } = Colors.SkyBlue;
        public bool ConnectSparkles { get; set; }

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            if (!ConnectSparkles)
                return;

            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeSize = 1f;
            canvas.StrokeColor = SparkleColor.WithAlpha(0.16f);
            foreach (var index in ConnectedStars)
            {
                var star = RainbowSparkleBackground.Sparkles[index];
                var targetX = dirtyRect.Left + dirtyRect.Width * star.X;
                var targetY = dirtyRect.Top + dirtyRect.Height * star.Y;
                canvas.DrawLine(CenterX, CenterY, targetX, targetY);
            }
        }
    }
}

