using Microsoft.Maui.Graphics;

namespace CommUnity.Controls;

// A small, stationary decoration behind page content. It does not receive touches.
public sealed class RainbowSparkleBackground : GraphicsView
{
    public static readonly BindableProperty SparkleColorProperty = BindableProperty.Create(
        nameof(SparkleColor), typeof(Color), typeof(RainbowSparkleBackground), Colors.Transparent,
        propertyChanged: (bindable, _, _) => ((RainbowSparkleBackground)bindable).Invalidate());

    public Color SparkleColor
    {
        get => (Color)GetValue(SparkleColorProperty);
        set => SetValue(SparkleColorProperty, value);
    }

    public RainbowSparkleBackground()
    {
        InputTransparent = true;
        Drawable = new SparkleDrawable(this);
        SetDynamicResource(IsVisibleProperty, "ThemeSparklesVisible");
        SetDynamicResource(SparkleColorProperty, "ThemeSparkleColor");
    }

    private sealed class SparkleDrawable(RainbowSparkleBackground view) : IDrawable
    {
        private static readonly (float X, float Y, float Size)[] Sparkles =
        [
            (0.08f, 0.12f, 8f), (0.91f, 0.18f, 6f),
            (0.12f, 0.38f, 5f), (0.88f, 0.48f, 9f),
            (0.07f, 0.68f, 7f), (0.93f, 0.79f, 6f),
            (0.17f, 0.91f, 5f)
        ];

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            canvas.StrokeColor = view.SparkleColor.WithAlpha(0.32f);
            canvas.StrokeSize = 1.25f;
            canvas.StrokeLineCap = LineCap.Round;

            foreach (var (xFraction, yFraction, size) in Sparkles)
            {
                var x = dirtyRect.Left + dirtyRect.Width * xFraction;
                var y = dirtyRect.Top + dirtyRect.Height * yFraction;
                canvas.DrawLine(x - size, y, x + size, y);
                canvas.DrawLine(x, y - size, x, y + size);
                canvas.DrawLine(x - size * 0.38f, y - size * 0.38f,
                    x + size * 0.38f, y + size * 0.38f);
                canvas.DrawLine(x - size * 0.38f, y + size * 0.38f,
                    x + size * 0.38f, y - size * 0.38f);
            }
        }
    }
}
