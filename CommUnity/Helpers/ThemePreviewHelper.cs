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
            MainText = "#512BD4",
            Background = "#FFFFFF",
            Accent = "#9880E5",
            Secondary = "#DFD8F7",
            DarkMainText = "#FDFDFD",
            DarkBackground = "#1F1933",
            DarkAccent = "#9880E5",
            DarkSecondary = "#392B59"
        },
        new Theme
        {
            Name = "1",
            MainText = "#083D77",
            Background = "#E8F7FA",
            Accent = "#1D8A99",
            Secondary = "#8ECAE6",
            DarkMainText = "#E8F7FA",
            DarkBackground = "#10283D",
            DarkAccent = "#1D8A99",
            DarkSecondary = "#21485D"
        },
        new Theme
        {
            Name = "2",
            MainText = "#6A0572",
            Background = "#F6BD60",
            Accent = "#AB83A1",
            Secondary = "#F28482",
            DarkMainText = "#F6BD60",
            DarkBackground = "#2A1730",
            DarkAccent = "#AB83A1",
            DarkSecondary = "#50304F"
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

    private const string DarkModePreference = "Theme.DarkMode";
    private const string SelectedThemePreference = "Theme.Selected";

    public static bool IsDarkMode { get; private set; }
    public static Theme SelectedTheme { get; private set; } = Previews[0];

    public static void InitializeMode()
    {
        var app = Application.Current!;
        IsDarkMode = Preferences.Default.Get(DarkModePreference, app.RequestedTheme == AppTheme.Dark);
        var savedName = Preferences.Default.Get(SelectedThemePreference, Previews[0].Name);
        SelectedTheme = Previews.FirstOrDefault(theme => theme.Name == savedName) ?? Previews[0];
        app.UserAppTheme = IsDarkMode ? AppTheme.Dark : AppTheme.Light;
        UpdatePreviews();
        ThemeColorService.Apply(SelectedTheme, IsDarkMode);
    }

    public static void SetDarkMode(bool isDarkMode)
    {
        IsDarkMode = isDarkMode;
        Preferences.Default.Set(DarkModePreference, isDarkMode);
        Application.Current!.UserAppTheme = isDarkMode ? AppTheme.Dark : AppTheme.Light;
        UpdatePreviews();
        ThemeColorService.Apply(SelectedTheme, IsDarkMode);
    }

    public static void SelectTheme(Theme theme)
    {
        if (!Previews.Contains(theme))
            return;
        SelectedTheme = theme;
        Preferences.Default.Set(SelectedThemePreference, theme.Name);
        UpdatePreviews();
        ThemeColorService.Apply(theme, IsDarkMode);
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
    public string AccessibilityDescription => IsSelected ? $"{Name}, selected" : $"Use {Name} theme";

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
        }
    }

    // Theme Preview
    public Brush Gradient
    {
        get
        {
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
