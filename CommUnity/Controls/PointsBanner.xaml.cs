namespace CommUnity.Controls;

public partial class PointsBanner : ContentView
{
    private CancellationTokenSource? _dismissal;

    public PointsBanner() => InitializeComponent();

    public async void Show(int delta, string sourceText)
    {
        if (delta == 0) return;

        _dismissal?.Cancel();
        var dismissal = new CancellationTokenSource();
        _dismissal = dismissal;

        bool isGain = delta > 0;
        var accent = ResolveThemeColor("ThemeAccentColor", Color.FromArgb("#326FA8"));
        var buttonText = ResolveThemeColor("ThemeButtonTextColor", Colors.White);
        var pageText = ResolveThemeColor("ThemeTextColor", Color.FromArgb("#243247"));
        IconLabel.Text = isGain ? "✦" : "⚠️";
        IconLabel.TextColor = isGain
            ? buttonText
            : ResolveThemeColor("SettingsDangerColor", Color.FromArgb("#DC2626"));
        Banner.BackgroundColor = isGain
            ? accent
            : ResolveThemeColor("ThemeSurfaceColor", Color.FromArgb("#E3EEF6"));
        Banner.Stroke = isGain
            ? buttonText
            : ResolveThemeColor("SettingsDangerColor", Color.FromArgb("#DC2626"));
        MessageLabel.TextColor = isGain ? buttonText : pageText;
        DismissButton.BackgroundColor = isGain
            ? buttonText
            : ResolveThemeColor("ThemeProfileBackgroundColor", Color.FromArgb("#E3EEF6"));
        DismissButton.TextColor = isGain ? accent : pageText;
        MessageLabel.Text = isGain
            ? $"+{delta} Unity Points added {sourceText.Trim()}."
            : $"{Math.Abs(delta)} Unity Points deducted {sourceText.Trim()}.";

        IsVisible = true;
        TranslationY = -16;
        Opacity = 0;
        await Task.WhenAll(
            this.FadeTo(1, 200, Easing.CubicOut),
            this.TranslateTo(0, 0, 200, Easing.CubicOut));

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4), dismissal.Token);
            await HideAsync();
        }
        catch (TaskCanceledException) { }
    }

    private async Task HideAsync()
    {
        if (!IsVisible) return;
        await Task.WhenAll(
            this.FadeTo(0, 180, Easing.CubicIn),
            this.TranslateTo(0, -12, 180, Easing.CubicIn));
        IsVisible = false;
    }

    private async void OnDismissClicked(object sender, EventArgs e)
    {
        _dismissal?.Cancel();
        await HideAsync();
    }

    private static Color ResolveThemeColor(string key, Color fallback) =>
        Application.Current?.Resources.TryGetValue(key, out var resource) == true && resource is Color color
            ? color : fallback;
}
