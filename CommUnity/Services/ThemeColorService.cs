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
        var isTidepool = theme.Name == "Tidepool";
        var isForrest = theme.Name == "Forrest";
        var isChristmas = theme.Name == "Christmas";
        var isSeasonal = theme.Name is "Christmas" or "Halloween" or "New Years" or "Easter";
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

        if (isTidepool)
        {
            surface = Color.FromArgb(isDarkMode ? "#123340" : "#DDEEE9");
            border = Color.FromArgb(isDarkMode ? "#3C747D" : "#91BEB8");
            muted = Color.FromArgb(isDarkMode ? "#A8C8CB" : "#45636A");
            buttonText = Color.FromArgb(isDarkMode ? "#071F2A" : "#FFFFFF");
            link = Color.FromArgb(isDarkMode ? "#5EE7D5" : "#086D72");
            navigation = Color.FromArgb(isDarkMode ? "#10313D" : "#D8EAE5");
            navigationText = Color.FromArgb(isDarkMode ? "#E5F6F3" : "#173D49");
            navigationBorder = border;
            tile = Color.FromArgb(isDarkMode ? "#1D4652" : "#EEF6F2");
        }

        if (isForrest)
        {
            surface = Color.FromArgb(isDarkMode ? "#22372D" : "#DFEADB");
            border = Color.FromArgb(isDarkMode ? "#66846A" : "#9DB69A");
            muted = Color.FromArgb(isDarkMode ? "#B8CDB8" : "#4F6858");
            buttonText = Color.FromArgb(isDarkMode ? "#17352F" : "#FFFFFF");
            link = Color.FromArgb(isDarkMode ? "#A3D38A" : "#2D6542");
            navigation = Color.FromArgb(isDarkMode ? "#1A3024" : "#D8E5D2");
            navigationText = Color.FromArgb(isDarkMode ? "#EEF3E5" : "#17352F");
            navigationBorder = border;
            tile = Color.FromArgb(isDarkMode ? "#2C4935" : "#EDF2E7");
        }

        if (isSeasonal)
        {
            // Use each palette's secondary shade for the cards and navigation,
            // keeping the brighter holiday colors on controls and highlights.
            surface = Color.FromArgb(isDarkMode ? theme.DarkSecondary : theme.Secondary);
            border = Mix(surface, text, isDarkMode ? 0.32f : 0.26f);
            navigation = surface;
            navigationText = text;
            navigationBorder = border;
            tile = Mix(surface, background, 0.38f);
            muted = Mix(background, text, 0.72f);
        }

        var borderBrush = isChristmas ? CandyCaneBrush(isDarkMode)
            : isNeonRainbow ? RainbowBorderBrush() : new SolidColorBrush(border);
        var accentBorderBrush = isChristmas ? CandyCaneBrush(isDarkMode)
            : isNeonRainbow ? RainbowBorderBrush() : new SolidColorBrush(accent);
        var dangerBorderBrush = isChristmas ? CandyCaneBrush(isDarkMode)
            : isNeonRainbow ? RainbowBorderBrush() : new SolidColorBrush(danger);
        var pageBackgroundBrush = new SolidColorBrush(background);
        Brush heroCardBrush = theme.Name == "Halloween"
            ? new LinearGradientBrush(new GradientStopCollection
                {
                    new(surface, 0f),
                    new(Color.FromArgb(isDarkMode ? "#512270" : "#D4B6E3"), 0.5f),
                    new(surface, 1f)
                }, new Point(0, 0), new Point(1, 1))
            : new SolidColorBrush(surface);
        var navigationBorderBrush = isChristmas ? CandyCaneBrush(isDarkMode)
            : isNeonRainbow ? RainbowBorderBrush() : new SolidColorBrush(navigationBorder);
        var reportColor = isNeonRainbow ? Color.FromArgb("#B98CFA")
            : isDefault ? Color.FromArgb(isDarkMode ? "#E58D7E" : "#D96C5F")
            : isGalaxy ? Color.FromArgb("#E07AC7")
            : isTidepool ? Color.FromArgb(isDarkMode ? "#57C3D6" : "#0B5B75")
            : isForrest ? Color.FromArgb(isDarkMode ? "#E2A47D" : "#D58B65")
            : theme.Name == "Christmas" ? Color.FromArgb(isDarkMode ? "#43C68C" : "#086B44")
            : theme.Name == "Halloween" ? Color.FromArgb(isDarkMode ? "#CF94EB" : "#683789")
            : theme.Name == "New Years" ? Color.FromArgb(isDarkMode ? "#B4C7DE" : "#526888")
            : theme.Name == "Easter" ? Color.FromArgb(isDarkMode ? "#91DAC2" : "#417263")
            : isThemeTwoLight ? Color.FromArgb("#DCA3BC") : tile;
        var reportBrush = isNeonRainbow ? RainbowReportBrush()
            : isGalaxy ? GalaxyReportBrush(isDarkMode)
            : isTidepool ? TidepoolReportBrush(isDarkMode)
            : isSeasonal ? new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(reportColor, 0f),
                    new(accent, 1f)
                }, new Point(0, 0), new Point(1, 1))
            : new SolidColorBrush(reportColor);
        var reportTextColor = isNeonRainbow ? Color.FromArgb("#171331")
            : isDefault ? Color.FromArgb("#172332")
            : isGalaxy ? Color.FromArgb(isDarkMode ? "#0B1027" : "#FFFFFF")
            : isTidepool ? Color.FromArgb(isDarkMode ? "#071F2A" : "#FFFFFF")
            : isForrest ? Color.FromArgb("#17352F")
            : isSeasonal ? ReadableText(reportColor)
            : isThemeTwoLight ? Color.FromArgb("#3F2846") : navigationText;

        return new Dictionary<string, object>
        {
            ["ThemeBackgroundColor"] = background,
            ["ThemePageBackgroundBrush"] = pageBackgroundBrush,
            ["ThemeHeroCardBrush"] = heroCardBrush,
            ["ThemeHalloweenVisible"] = theme.Name == "Halloween",
            ["ThemeNewYearsVisible"] = theme.Name == "New Years",
            ["ThemeEasterVisible"] = theme.Name == "Easter",
            ["ThemeEasterEggPink"] = Color.FromArgb(isDarkMode ? "#EBAED1" : "#C97EAE"),
            ["ThemeEasterEggYellow"] = Color.FromArgb(isDarkMode ? "#F0D58A" : "#C7A740"),
            ["ThemeEasterEggMint"] = Color.FromArgb(isDarkMode ? "#91DAC2" : "#5C9C81"),
            ["ThemeSparklesVisible"] = isNeonRainbow,
            ["ThemeSparkleColor"] = Color.FromArgb(isDarkMode ? "#89E8FF" : "#8264C8"),
            ["ThemeTidepoolVisible"] = isTidepool,
            ["ThemeTidepoolRippleColor"] = Color.FromArgb(isDarkMode ? "#6ADFD5" : "#41B4AE")
                .WithAlpha(isDarkMode ? 0.18f : 0.13f),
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
            ["ThemeAccentBorderBrush"] = accentBorderBrush,
            ["ThemeDangerBorderBrush"] = dangerBorderBrush,
            ["ThemeMutedTextColor"] = muted,
            ["ThemeAccentColor"] = accent,
            ["ThemeButtonBorderColor"] = isNeonRainbow ? Color.FromArgb("#FF4CA8") : accent,
            ["ThemeButtonBorderWidth"] = 0d,
            ["ThemeButtonTextColor"] = buttonText,
            ["ThemeLinkColor"] = link,
            ["ThemeDisabledColor"] = Mix(background, text, 0.18f),
            ["ThemeLockOverlayColor"] = Mix(background, text, 0.18f).WithAlpha(0.5f),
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
            ["NavigationReportTextColor"] = reportTextColor,
            ["NavigationReportOutlineBrush"] = new SolidColorBrush(reportTextColor)
        };
    }

    private static Brush CandyCaneBrush(bool isDarkMode)
    {
        var stops = new GradientStopCollection();
        for (var index = 0; index < 8; index++)
        {
            var color = Color.FromArgb(index % 2 == 0
                ? isDarkMode ? "#CC6571" : "#A83D4B"
                : isDarkMode ? "#E8D3CF" : "#FFF8F5");
            stops.Add(new GradientStop(color, index / 8f));
            stops.Add(new GradientStop(color, (index + 1) / 8f));
        }
        return new LinearGradientBrush(stops, new Point(0, 0), new Point(1, 1));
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

    private static Brush TidepoolReportBrush(bool isDarkMode) => new LinearGradientBrush(
        new GradientStopCollection
        {
            new(Color.FromArgb(isDarkMode ? "#57C3D6" : "#0B5B75"), 0f),
            new(Color.FromArgb(isDarkMode ? "#5EE7D5" : "#087F83"), 1f)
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
