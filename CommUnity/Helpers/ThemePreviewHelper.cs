using System.Collections.ObjectModel;
using System.ComponentModel;

namespace CommUnity.Helpers;

public static class ThemePreviewHelper
{
    public static ObservableCollection<Theme> Previews { get; } =
    [
        new Theme
        {
            Name = "Default",
            MainText = "#243247",
            Background = "#F8F9F6",
            Accent = "#326FA8",
            Secondary = "#EAF2F8",
            DarkMainText = "#F3F6FA",
            DarkBackground = "#121C2B",
            DarkAccent = "#77B8E8",
            DarkSecondary = "#1D2B3D"
        },
        new Theme
        {
            Name = "Rainbow",
            MainText = "#172449",
            Background = "#F7F7FF",
            Accent = "#087BCE",
            Secondary = "#E8DFFF",
            DarkMainText = "#F5F3FF",
            DarkBackground = "#0D1025",
            DarkAccent = "#35E6E9",
            DarkSecondary = "#252049"
        },
        new Theme
        {
            Name = "Dusk",
            MainText = "#3F2846",
            Background = "#FAF7FB",
            Accent = "#80518A",
            Secondary = "#E9DDEB",
            DarkMainText = "#F6BD60",
            DarkBackground = "#2A1730",
            DarkAccent = "#AB83A1",
            DarkSecondary = "#50304F"
        },
        new Theme
        {
            Name = "Galaxy",
            MainText = "#1C2851",
            Background = "#E9EDFF",
            Accent = "#5B5BB6",
            Secondary = "#D7DCF8",
            DarkMainText = "#F4F2FF",
            DarkBackground = "#080B1E",
            DarkAccent = "#9AA8FF",
            DarkSecondary = "#25204B"
        },
        new Theme
        {
            Name = "Tidepool",
            MainText = "#173D49",
            Background = "#F7F5EC",
            Accent = "#087F83",
            Secondary = "#DDEEE9",
            DarkMainText = "#E5F6F3",
            DarkBackground = "#071F2A",
            DarkAccent = "#5EE7D5",
            DarkSecondary = "#123340"
        },
        new Theme
        {
            Name = "Forrest",
            MainText = "#17352F",
            Background = "#F5F4E9",
            Accent = "#356B49",
            Secondary = "#DFEADB",
            DarkMainText = "#EEF3E5",
            DarkBackground = "#111E18",
            DarkAccent = "#A3D38A",
            DarkSecondary = "#22372D"
        },
        new Theme
        {
            Name = "Christmas",
            MainText = "#39242C",
            Background = "#FFF9F5",
            Accent = "#B52D3B",
            Secondary = "#FCECE8",
            DarkMainText = "#FFF2E8",
            DarkBackground = "#1C1119",
            DarkAccent = "#F07883",
            DarkSecondary = "#382029"
        },
        new Theme
        {
            Name = "Halloween",
            MainText = "#39244D",
            Background = "#F5EEF8",
            Accent = "#A84A0B",
            Secondary = "#E8D9F0",
            DarkMainText = "#F8EAFB",
            DarkBackground = "#130B20",
            DarkAccent = "#FFAA52",
            DarkSecondary = "#2C1740"
        },
        new Theme
        {
            Name = "New Years",
            MainText = "#1F2A44",
            Background = "#F6F5FA",
            Accent = "#795811",
            Secondary = "#E3E9F2",
            DarkMainText = "#F3F4FA",
            DarkBackground = "#0A1125",
            DarkAccent = "#F0CA72",
            DarkSecondary = "#1F2942"
        },
        new Theme
        {
            Name = "Easter",
            MainText = "#344B48",
            Background = "#F5FBF4",
            Accent = "#75569A",
            Secondary = "#FBE6EF",
            DarkMainText = "#F8F5EF",
            DarkBackground = "#1B3030",
            DarkAccent = "#EBAED1",
            DarkSecondary = "#2F4543"
        },
        new Theme
        {
            Name = "Techtorium",
            MainText = "#172B54",
            Background = "#FDFDFD",
            Accent = "#8CC63F",
            Secondary = "#DCEACD",
            DarkMainText = "#FDFDFD",
            DarkBackground = "#172B54",
            DarkAccent = "#8CC63F",
            DarkSecondary = "#476E64"
        }
    ];

    static ThemePreviewHelper()
    {
        for (var index = 0; index < Previews.Count; index++)
        {
            Previews[index].PreviewRow = index / 4;
            Previews[index].PreviewColumn = index % 4;
        }
    }

    private const string DarkModePreference = "Theme.DarkMode";
    private const string SelectedThemePreference = "Theme.Selected";

    public static bool IsDarkMode { get; private set; }
    public static Theme SelectedTheme { get; private set; } = Previews[0];
    public static event Action? ThemeChanged;

    public static void InitializeMode()
    {
        var app = Application.Current!;
        IsDarkMode = Preferences.Default.Get(DarkModePreference, app.RequestedTheme == AppTheme.Dark);
        var savedName = Preferences.Default.Get(SelectedThemePreference, Previews[0].Name);
        if (savedName == "1")
        {
            savedName = "Rainbow";
            Preferences.Default.Set(SelectedThemePreference, savedName);
        }
        SelectedTheme = Previews.FirstOrDefault(theme => theme.Name == savedName) ?? Previews[0];
        app.UserAppTheme = IsDarkMode ? AppTheme.Dark : AppTheme.Light;
        UpdatePreviews();
        ThemeColorService.Apply(SelectedTheme, IsDarkMode);
    }

    public static void SetDarkMode(bool isDarkMode)
    {
        if (IsDarkMode == isDarkMode)
            return;
        IsDarkMode = isDarkMode;
        Preferences.Default.Set(DarkModePreference, isDarkMode);
        Application.Current!.UserAppTheme = isDarkMode ? AppTheme.Dark : AppTheme.Light;
        UpdatePreviews();
        ThemeColorService.Apply(SelectedTheme, IsDarkMode);
        ThemeChanged?.Invoke();
    }

    public static void SelectTheme(Theme theme)
    {
        if (!Previews.Contains(theme) || ReferenceEquals(SelectedTheme, theme))
            return;
        SelectedTheme = theme;
        Application.Current!.UserAppTheme = IsDarkMode ? AppTheme.Dark : AppTheme.Light;
        Preferences.Default.Set(SelectedThemePreference, theme.Name);
        UpdatePreviews();
        ThemeColorService.Apply(theme, IsDarkMode);
        ThemeChanged?.Invoke();
    }

    private static void UpdatePreviews()
    {
        foreach (var preview in Previews)
        {
            preview.IsDarkMode = IsDarkMode;
            preview.IsSelected = ReferenceEquals(preview, SelectedTheme);
        }
    }

    public static void AddPreview(Theme preview)
    {
        preview.IsDarkMode = IsDarkMode;
        preview.PreviewRow = Previews.Count / 4;
        preview.PreviewColumn = Previews.Count % 4;
        Previews.Add(preview);
    }
}

public sealed class Theme : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public required string Name { get; init; }
    public required string MainText { get; init; }
    public required string Background { get; init; }
    public required string Accent { get; init; }
    public required string Secondary { get; init; }
    public int PreviewRow { get; internal set; }
    public int PreviewColumn { get; internal set; }
    public string DarkMainText { get; init; } = "#FDFDFD";
    public string DarkBackground { get; init; } = "#1F1F1F";
    public string? DarkAccent { get; init; }
    public string DarkSecondary { get; init; } = "#404040";

    private bool _isSelected;
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;
            _isSelected = value;
            OnPropertyChanged(nameof(SelectionBorderWidth));
            OnPropertyChanged(nameof(AccessibilityDescription));
        }
    }

    public int SelectionBorderWidth => IsSelected ? 4 : 1;
    public string PreviewSymbol => Name switch
    {
        "Galaxy" => "✦",
        "Christmas" => "❄",
        "Halloween" => "🦇",
        "New Years" => "✦",
        "Easter" => "🥚",
        _ => string.Empty
    };
    public Color PreviewSymbolColor => Name == "Galaxy" && !IsDarkMode
        ? Color.FromArgb("#263366") : Colors.White;
    public string AccessibilityDescription => IsSelected
        ? $"{Name}, selected"
        : $"Use {Name} theme";

    private bool _isDarkMode;
    public bool IsDarkMode
    {
        get => _isDarkMode;
        set
        {
            if (_isDarkMode == value)
                return;
            _isDarkMode = value;
            OnPropertyChanged(nameof(Gradient));
            OnPropertyChanged(nameof(PreviewSymbolColor));
        }
    }

    // Theme Preview
    public Brush Gradient
    {
        get
        {
            if (Name == "Rainbow")
            {
                var rainbow = new[] { "#FF4CA8", "#A668FF", "#35E6E9", "#B7F75B" };
                var rainbowStops = new GradientStopCollection();
                for (var index = 0; index < rainbow.Length; index++)
                    rainbowStops.Add(new GradientStop(Color.FromArgb(rainbow[index]),
                        (float)index / (rainbow.Length - 1)));
                return new LinearGradientBrush(rainbowStops, new Point(0, 0), new Point(1, 1));
            }

            if (Name == "Galaxy")
            {
                var galaxyColors = IsDarkMode
                    ? new[] { "#090B22", "#713AA4", "#3369BA", "#080B1E" }
                    : new[] { "#E9EDFF", "#AE9ADF", "#A5C8F5", "#F0EEFF" };
                var galaxyStops = new GradientStopCollection();
                for (var index = 0; index < galaxyColors.Length; index++)
                    galaxyStops.Add(new GradientStop(Color.FromArgb(galaxyColors[index]),
                        (float)index / (galaxyColors.Length - 1)));
                return new LinearGradientBrush(galaxyStops, new Point(0, 0), new Point(1, 1));
            }

            if (Name == "Tidepool")
            {
                var tidepoolColors = IsDarkMode
                    ? new[] { "#071F2A", "#135C68", "#5EE7D5", "#E5D1AA" }
                    : new[] { "#F7F5EC", "#B9DDD3", "#50B1AD", "#173D49" };
                var tidepoolStops = new GradientStopCollection();
                for (var index = 0; index < tidepoolColors.Length; index++)
                    tidepoolStops.Add(new GradientStop(Color.FromArgb(tidepoolColors[index]),
                        (float)index / (tidepoolColors.Length - 1)));
                return new LinearGradientBrush(tidepoolStops, new Point(0, 0), new Point(1, 1));
            }

            if (Name == "Forrest")
            {
                var forrestColors = IsDarkMode
                    ? new[] { "#111E18", "#31523A", "#A3D38A", "#E2A47D" }
                    : new[] { "#F5F4E9", "#B8CEAF", "#356B49", "#D58B65" };
                var forrestStops = new GradientStopCollection();
                for (var index = 0; index < forrestColors.Length; index++)
                    forrestStops.Add(new GradientStop(Color.FromArgb(forrestColors[index]),
                        (float)index / (forrestColors.Length - 1)));
                return new LinearGradientBrush(forrestStops, new Point(0, 0), new Point(1, 1));
            }

            var holidayColors = Name switch
            {
                "Christmas" => IsDarkMode
                    ? new[] { "#1C1119", "#B52D3B", "#086B44", "#EAC475" }
                    : new[] { "#FFF9F5", "#B52D3B", "#086B44", "#EAC475" },
                "Halloween" => IsDarkMode
                    ? new[] { "#130B20", "#512270", "#9A4DAD", "#FFAA52" }
                    : new[] { "#39244D", "#754280", "#BA79C8", "#E77315" },
                "New Years" => IsDarkMode
                    ? new[] { "#0A1125", "#25395F", "#F0CA72", "#C7D3E4" }
                    : new[] { "#1F2A44", "#526888", "#E4B854", "#EDF0F6" },
                "Easter" => IsDarkMode
                    ? new[] { "#8ABFA9", "#DFACC6", "#EBD18C", "#A7C5E8" }
                    : new[] { "#B9E8D3", "#F9DCEB", "#FAE7A0", "#C9DAF2" },
                _ => null
            };
            if (holidayColors is not null)
            {
                var holidayStops = new GradientStopCollection();
                for (var index = 0; index < holidayColors.Length; index++)
                    holidayStops.Add(new GradientStop(Color.FromArgb(holidayColors[index]),
                        (float)index / (holidayColors.Length - 1)));
                return new LinearGradientBrush(holidayStops, new Point(0, 0), new Point(1, 1));
            }

            var palette = IsDarkMode
                ? new[] { DarkBackground, DarkSecondary, DarkAccent ?? Accent, DarkMainText }
                : new[] { Background, Secondary, Accent, MainText };
            var colors = palette
                .Select(Color.FromArgb)
                .ToArray();

            var stops = new GradientStopCollection();
            for (var index = 0; index < colors.Length; index++)
            {
                stops.Add(new GradientStop
                {
                    Color = colors[index],
                    Offset = (float)index / (colors.Length - 1)
                });
            }

            return new LinearGradientBrush(stops, new Point(0, 0), new Point(1, 1));
        }
    }
}
