using CommUnity.Helpers;

namespace CommUnity;

public static class ThemeColorService
{
    public static void Apply(Theme theme, bool isDarkMode)
    {
        var resources = Application.Current!.Resources;
        foreach (var (key, color) in BuildColors(theme, isDarkMode))
            resources[key] = color;
    }

    // Semantic roles keep existing pages, templates and navigation in sync.
    public static IReadOnlyDictionary<string, Color> BuildColors(Theme theme, bool isDarkMode)
    {
        var background = Color.FromArgb(isDarkMode ? theme.DarkBackground : theme.Background);
        var text = Color.FromArgb(isDarkMode ? theme.DarkMainText : theme.MainText);
        var accent = Color.FromArgb(isDarkMode ? theme.DarkAccent ?? theme.Accent : theme.Accent);
        var surface = Mix(background, text, 0.08f);
        var border = Mix(background, text, 0.35f);
        var muted = Mix(background, text, 0.88f);
        var buttonText = ReadableText(accent);
        var link = Contrast(accent, background) >= 4.5 ? accent : text;
        // Raise the dark navigation surface above the page instead of reusing
        // MainText, which can be identical to the dark page background.
        var navigation = isDarkMode
            ? Mix(background, Color.FromArgb("#FDFDFD"), 0.16f)
            : Color.FromArgb(theme.MainText);
        var navigationText = ReadableText(navigation);
        var navigationBorder = isDarkMode ? Mix(navigation, navigationText, 0.22f) : navigation;
        var tile = Mix(navigation, navigationText, 0.1f);
        var danger = Color.FromArgb(isDarkMode ? "#FFB4AB" : "#B3261E");

        return new Dictionary<string, Color>
        {
            ["ThemeBackgroundColor"] = background,
            ["ThemeTextColor"] = text,
            ["ThemeSurfaceColor"] = surface,
            ["ThemeBorderColor"] = border,
            ["ThemeMutedTextColor"] = muted,
            ["ThemeAccentColor"] = accent,
            ["ThemeButtonTextColor"] = buttonText,
            ["ThemeLinkColor"] = link,
            ["ThemeDisabledColor"] = Mix(background, text, 0.18f),
            ["ThemeLockOverlayColor"] = Mix(background, text, 0.18f).WithAlpha(0.72f),
            ["ThemeLockBadgeColor"] = background.WithAlpha(0.9f),
            ["ThemeDisabledTextColor"] = muted,
            ["ToggleOnColor"] = isDarkMode ? accent : Color.FromArgb(theme.MainText),
            ["ToggleOffColor"] = Mix(background, text, 0.18f),
            ["ToggleThumbColor"] = Color.FromArgb("#FDFDFD"),
            ["ToggleGripColor"] = Color.FromArgb(theme.MainText),
            ["SettingsBackgroundColor"] = background,
            ["SettingsTextColor"] = text,
            ["SettingsAccentColor"] = link,
            ["SettingsPlaceholderColor"] = muted,
            ["SettingsDangerColor"] = danger,
            ["NavigationBarColor"] = navigation,
            ["NavigationBorderColor"] = navigationBorder,
            ["NavigationTileColor"] = tile,
            ["NavigationTextColor"] = navigationText,
            ["NavigationSelectedTileColor"] = accent,
            ["NavigationSelectedTextColor"] = buttonText,
            ["NavigationReportColor"] = tile
        };
    }

    private static Color Mix(Color from, Color to, float amount) => new(
        from.Red + (to.Red - from.Red) * amount,
        from.Green + (to.Green - from.Green) * amount,
        from.Blue + (to.Blue - from.Blue) * amount);

    private static Color ReadableText(Color background)
    {
        var navy = Color.FromArgb("#172B54");
        var white = Color.FromArgb("#FDFDFD");
        if (Contrast(background, navy) >= 4.5)
            return navy;
        if (Contrast(background, white) >= 4.5)
            return white;
        return Colors.Black;
    }

    private static double Contrast(Color first, Color second)
    {
        static double Luminance(Color color)
        {
            static double Linear(double value) => value <= 0.04045
                ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
            return 0.2126 * Linear(color.Red) + 0.7152 * Linear(color.Green) + 0.0722 * Linear(color.Blue);
        }

        var a = Luminance(first);
        var b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }
}
