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
    public static IReadOnlyDictionary<string, object> BuildColors(Theme theme, bool isDarkMode)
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
        var isNeonRainbow = theme.Name == "Rainbow";
        var isDefault = theme.Name == "Default";
        var isGalaxy = theme.Name == "Galaxy";
        var isThemeTwoLight = theme.Name == "2" && !isDarkMode;

        if (isThemeTwoLight)
        {
            surface = Color.FromArgb("#F1EAF3");
            border = Color.FromArgb("#BA9FC2");
            muted = Color.FromArgb("#775D7B");
            buttonText = Colors.White;
            link = Color.FromArgb("#63336F");
            navigation = Color.FromArgb("#E9DDEB");
            navigationText = Color.FromArgb("#3F2846");
            navigationBorder = Color.FromArgb("#BA9FC2");
            tile = Color.FromArgb("#F8F2F8");
        }

        if (isDefault)
        {
            surface = Color.FromArgb(isDarkMode ? "#1D2B3D" : "#E3EEF6");
            border = Color.FromArgb(isDarkMode ? "#40566C" : "#8FB2CD");
            buttonText = Color.FromArgb(isDarkMode ? "#122033" : "#FFFFFF");
            navigation = Color.FromArgb(isDarkMode ? "#1D2B3D" : "#D3E6F3");
            navigationText = Color.FromArgb(isDarkMode ? "#F3F6FA" : "#243247");
            navigationBorder = Color.FromArgb(isDarkMode ? "#40566C" : "#86ABC7");
            tile = Color.FromArgb(isDarkMode ? "#293C53" : "#F8F9F6");
            link = Color.FromArgb(isDarkMode ? "#77B8E8" : "#1F5A91");
        }

        if (isNeonRainbow)
        {
            // Keep text and large surfaces calm; let the edges carry the neon colors.
            surface = Color.FromArgb(isDarkMode ? "#1B1B3C" : "#EEEFFF");
            border = Color.FromArgb(isDarkMode ? "#A668FF" : "#7554CF");
            navigation = Color.FromArgb(isDarkMode ? "#171331" : "#F1EEFF");
            navigationText = Color.FromArgb(isDarkMode ? "#F5F3FF" : "#172449");
            navigationBorder = Color.FromArgb("#A668FF");
            tile = Color.FromArgb(isDarkMode ? "#29224C" : "#E3E5FF");
            link = Color.FromArgb(isDarkMode ? "#35E6E9" : "#075D9D");
        }

        if (isGalaxy)
        {
            // The artwork supplies the detail; solid cards and tiles keep text legible.
            surface = Color.FromArgb(isDarkMode ? "#171C3A" : "#F1F0FF");
            border = Color.FromArgb(isDarkMode ? "#53639B" : "#9AA7D6");
            muted = Color.FromArgb(isDarkMode ? "#C4C7DE" : "#46547D");
            buttonText = Color.FromArgb(isDarkMode ? "#0B1027" : "#FFFFFF");
            link = Color.FromArgb(isDarkMode ? "#A6DCFF" : "#393B95");
            navigation = Colors.Transparent;
            navigationText = Color.FromArgb(isDarkMode ? "#F4F2FF" : "#1C2851");
            navigationBorder = Color.FromArgb(isDarkMode ? "#8994CE" : "#687DB4");
            tile = Color.FromArgb(isDarkMode ? "#262A50" : "#E9E9FF");
        }

        var borderBrush = isNeonRainbow ? RainbowBorderBrush() : new SolidColorBrush(border);
        var pageBackgroundBrush = new SolidColorBrush(background);
        var navigationBorderBrush = isNeonRainbow ? RainbowBorderBrush() : new SolidColorBrush(navigationBorder);
        var reportColor = isNeonRainbow ? Color.FromArgb("#B98CFA")
            : isDefault ? Color.FromArgb(isDarkMode ? "#E58D7E" : "#D96C5F")
            : isGalaxy ? Color.FromArgb("#E07AC7")
            : isThemeTwoLight ? Color.FromArgb("#DCA3BC") : tile;
        var reportBrush = isNeonRainbow ? RainbowReportBrush()
            : isGalaxy ? GalaxyReportBrush(isDarkMode) : new SolidColorBrush(reportColor);

        return new Dictionary<string, object>
        {
            ["ThemeBackgroundColor"] = background,
            ["ThemePageBackgroundBrush"] = pageBackgroundBrush,
            ["ThemeSparklesVisible"] = isNeonRainbow,
            ["ThemeSparkleColor"] = Color.FromArgb(isDarkMode ? "#89E8FF" : "#8264C8"),
            ["ThemeGalaxyVisible"] = isGalaxy,
            ["ThemeGalaxyDarkVisible"] = isGalaxy && isDarkMode,
            ["ThemeGalaxyLightVisible"] = isGalaxy && !isDarkMode,
            ["ThemeGalaxyScrimColor"] = isGalaxy
                ? Color.FromArgb(isDarkMode ? "#59040718" : "#24FFFFFF") : Colors.Transparent,
            ["ThemeAuthPanelColor"] = isGalaxy
                ? Color.FromArgb(isDarkMode ? "#B30C1028" : "#D9F8F7FF") : Colors.Transparent,
            ["ThemeAuthFieldColor"] = isGalaxy
                ? Color.FromArgb(isDarkMode ? "#A10A0F25" : "#D9FFFFFF") : Colors.Transparent,
            ["ThemeProfileBackgroundColor"] = isGalaxy
                ? Color.FromArgb(isDarkMode ? "#D9171C3A" : "#E8F1F0FF") : surface,
            ["ThemeTextColor"] = text,
            ["ThemeSurfaceColor"] = surface,
            ["ThemeBorderColor"] = border,
            ["ThemeBorderBrush"] = borderBrush,
            ["ThemeMutedTextColor"] = muted,
            ["ThemeAccentColor"] = accent,
            ["ThemeButtonBorderColor"] = isNeonRainbow ? Color.FromArgb("#FF4CA8") : accent,
            ["ThemeButtonBorderWidth"] = 0d,
            ["ThemeButtonTextColor"] = buttonText,
            ["ThemeLinkColor"] = link,
            ["ThemeDisabledColor"] = Mix(background, text, 0.18f),
            ["ThemeLockOverlayColor"] = Mix(background, text, 0.18f).WithAlpha(0.72f),
            ["ThemeLockBadgeColor"] = background.WithAlpha(0.9f),
            ["ThemeDisabledTextColor"] = muted,
            ["ToggleOnColor"] = isDarkMode ? accent : Color.FromArgb(theme.MainText),
            ["ToggleOffColor"] = Mix(background, text, 0.18f),
            ["ToggleThumbColor"] = Color.FromArgb("#FDFDFD"),
            ["ToggleGripColor"] = Color.FromArgb(theme.Name == "2" && isDarkMode
                ? "#6A0572" : theme.MainText),
            ["SettingsBackgroundColor"] = background,
            ["SettingsTextColor"] = text,
            ["SettingsAccentColor"] = link,
            ["SettingsPlaceholderColor"] = muted,
            ["SettingsDangerColor"] = danger,
            ["NavigationBarColor"] = navigation,
            ["NavigationBorderColor"] = navigationBorder,
            ["NavigationBorderBrush"] = navigationBorderBrush,
            ["NavigationTileColor"] = tile,
            ["NavigationTextColor"] = navigationText,
            ["NavigationSelectedTileColor"] = isNeonRainbow
                ? Color.FromArgb(isDarkMode ? "#35E6E9" : "#C5F5F4")
                : isDefault ? Color.FromArgb(isDarkMode ? "#77B8E8" : "#326FA8")
                : isGalaxy ? Color.FromArgb(isDarkMode ? "#9AA8FF" : "#5B5BB6")
                : isThemeTwoLight ? Color.FromArgb("#80518A") : accent,
            ["NavigationSelectedTextColor"] = isNeonRainbow ? Color.FromArgb("#171331")
                : isDefault ? Color.FromArgb(isDarkMode ? "#122033" : "#FFFFFF")
                : isGalaxy ? Color.FromArgb(isDarkMode ? "#0B1027" : "#FFFFFF")
                : isThemeTwoLight ? Colors.White : buttonText,
            ["NavigationReportColor"] = reportColor,
            ["NavigationReportBrush"] = reportBrush,
            ["NavigationReportTextColor"] = isNeonRainbow ? Color.FromArgb("#171331")
                : isDefault ? Color.FromArgb("#172332")
                : isGalaxy ? Color.FromArgb(isDarkMode ? "#0B1027" : "#FFFFFF")
                : isThemeTwoLight ? Color.FromArgb("#3F2846") : navigationText
        };
    }

    private static Brush RainbowBorderBrush() => new LinearGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromArgb("#FF4CA8"), 0f),
            new(Color.FromArgb("#A668FF"), 0.33f),
            new(Color.FromArgb("#35E6E9"), 0.67f),
            new(Color.FromArgb("#B7F75B"), 1f)
        },
        new Point(0, 0), new Point(1, 1));

    private static Brush RainbowReportBrush() => new LinearGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromArgb("#FF8CCB"), 0f),
            new(Color.FromArgb("#B69BFF"), 0.5f),
            new(Color.FromArgb("#65E8E9"), 1f)
        },
        new Point(0, 0), new Point(1, 1));

    private static Brush GalaxyReportBrush(bool isDarkMode) => new LinearGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromArgb(isDarkMode ? "#BF84F4" : "#875BCC"), 0f),
            new(Color.FromArgb(isDarkMode ? "#83B8FF" : "#4C78C2"), 0.5f),
            new(Color.FromArgb(isDarkMode ? "#E895D3" : "#B95B9D"), 1f)
        },
        new Point(0, 0), new Point(1, 1));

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
