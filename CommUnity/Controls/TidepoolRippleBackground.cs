using Microsoft.Maui.Graphics;

namespace CommUnity.Controls;

public sealed class TidepoolRippleBackground : GraphicsView
{
    public static readonly BindableProperty RippleColorProperty = BindableProperty.Create(
        nameof(RippleColor), typeof(Color), typeof(TidepoolRippleBackground), Colors.Transparent,
        propertyChanged: (bindable, _, _) => ((TidepoolRippleBackground)bindable).Invalidate());

    public Color RippleColor
    {
        get => (Color)GetValue(RippleColorProperty);
        set => SetValue(RippleColorProperty, value);
    }

    public TidepoolRippleBackground()
    {
        InputTransparent = true;
        Drawable = new RippleDrawable(this);
        SetDynamicResource(IsVisibleProperty, "ThemeTidepoolVisible");
        SetDynamicResource(RippleColorProperty, "ThemeTidepoolRippleColor");
    }

    private sealed class RippleDrawable(TidepoolRippleBackground view) : IDrawable
    {
        private static readonly (float X, float Y, float Radius)[] Ripples =
        [
            (0.02f, 0.19f, 28f),
            (0.95f, 0.46f, 38f),
            (0.08f, 0.79f, 24f)
        ];

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            canvas.StrokeColor = view.RippleColor;
            canvas.StrokeSize = 1.25f;

            foreach (var (xFraction, yFraction, radius) in Ripples)
            {
                var x = dirtyRect.Left + dirtyRect.Width * xFraction;
                var y = dirtyRect.Top + dirtyRect.Height * yFraction;
                canvas.DrawEllipse(x - radius, y - radius, radius * 2, radius * 2);
                canvas.DrawEllipse(x - radius * 1.55f, y - radius * 1.55f,
                    radius * 3.1f, radius * 3.1f);
            }
        }
    }
}
