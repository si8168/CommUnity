using System.Collections.ObjectModel;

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
            Secondary = "#DFD8F7"
        },
        new Theme
        {
            Name = "1",
            MainText = "#083D77",
            Background = "#E8F7FA",
            Accent = "#1D8A99",
            Secondary = "#8ECAE6"
        },
        new Theme
        {
            Name = "2",
            MainText = "#6A0572",
            Background = "#F6BD60",
            Accent = "#AB83A1",
            Secondary = "#F28482"
        }
    ];

    public static void AddPreview(Theme preview) => Previews.Add(preview);
}

public sealed class Theme
{
    public required string Name { get; init; }
    public required string MainText { get; init; }
    public required string Background { get; init; }
    public required string Accent { get; init; }
    public required string Secondary { get; init; }

    // Theme Preview
    public Brush Gradient
    {
        get
        {
            var colors = new[] { Background, Secondary, Accent, MainText }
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
