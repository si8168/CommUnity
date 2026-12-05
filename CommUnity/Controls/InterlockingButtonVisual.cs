using System.ComponentModel;
using Microsoft.Maui.Graphics;
using Color = Microsoft.Maui.Graphics.Color;
using Point = Microsoft.Maui.Graphics.Point;

#if ANDROID
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using MauiColor = Microsoft.Maui.Graphics.Color;
using NativeColor = Android.Graphics.Color;
using Paint = Android.Graphics.Paint;
using RectF = Android.Graphics.RectF;
using Path = Android.Graphics.Path;
using View = Android.Views.View;
#endif

namespace CommUnity.Controls;

public static partial class InterlockingButtonVisual
{
    public static readonly BindableProperty UsePlanesProperty = BindableProperty.CreateAttached(
        "UsePlanes", typeof(bool), typeof(InterlockingButtonVisual), false,
        propertyChanged: OnUsePlanesChanged);

    public static bool GetUsePlanes(BindableObject view) => (bool)view.GetValue(UsePlanesProperty);

    public static void SetUsePlanes(BindableObject view, bool value) => view.SetValue(UsePlanesProperty, value);

    private static void OnUsePlanesChanged(BindableObject view, object oldValue, object newValue)
    {
        if (view is not Button button)
            return;

        if (Equals(oldValue, newValue))
            return;

        if ((bool)newValue)
        {
            button.HandlerChanged += OnHandlerChanged;
            button.PropertyChanged += OnButtonPropertyChanged;
            ScheduleApply(button);
        }
        else
        {
            button.HandlerChanged -= OnHandlerChanged;
            button.PropertyChanged -= OnButtonPropertyChanged;
        }
    }

    private static void OnHandlerChanged(object? sender, EventArgs e)
    {
        if (sender is Button button)
            ScheduleApply(button);
    }

    private static void OnButtonPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not Button button)
            return;

        if (e.PropertyName is nameof(Button.BackgroundColor) or nameof(Button.Background)
            or nameof(Button.BorderColor) or nameof(Button.BorderWidth)
            or nameof(Button.Text) or nameof(Button.TextColor)
            or nameof(Button.CornerRadius) or nameof(Button.FontSize)
            or nameof(Button.FontAttributes) or nameof(Button.Padding)
            or nameof(Button.IsEnabled))
            ScheduleApply(button);
    }

    private static void ScheduleApply(Button button)
    {
        if (button.Dispatcher is { } dispatcher)
            dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(100), () => Apply(button));
        else
            Apply(button);
    }

    private static void Apply(Button button)
    {
        if (!GetUsePlanes(button) || button.Handler is null || string.IsNullOrWhiteSpace(button.Text))
            return;

        if ((button.BackgroundColor.Alpha < 0.01f && button.BorderWidth < 0.5) ||
            (button.Text.Length == 1 && !char.IsLetterOrDigit(button.Text[0])))
            return;

        var background = button.BackgroundColor.Alpha < 0.01f
            ? ThemeColor("ThemeBackgroundColor", Colors.White)
            : button.BackgroundColor;
        var isSecondary = button.BorderWidth >= 0.5;
        var accent = isSecondary
            ? button.BorderColor
            : ThemeColor("ThemeAccentColor", Color.FromArgb("#326FA8"));

        var deepAccent = new Color(background.Red * 0.08f,
            background.Green * 0.72f, background.Blue * 0.72f);
        var upperPlane = isSecondary ? accent : deepAccent;
        var lowerPlane = (isSecondary
                ? Mix(accent, ThemeColor("ThemeAccentColor", accent))
                : Colors.White);

        ApplyPlatform(button, background, upperPlane, lowerPlane, isSecondary,
            IsLightMode(), IsDarkText(button.TextColor));
    }

    private static bool IsLightMode() => Application.Current?.UserAppTheme != AppTheme.Dark;

    internal static bool IsDarkText(Color color) =>
        color.Red * 0.2126f + color.Green * 0.7152f + color.Blue * 0.0722f < 0.5f;

    private static Color ThemeColor(string key, Color fallback) =>
        Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
            ? color : fallback;

    internal static Color Mix(Color first, Color second) => Blend(first, second, 0.5f);

    internal static Color Blend(Color first, Color second, float amount) => new(
        first.Red + (second.Red - first.Red) * amount,
        first.Green + (second.Green - first.Green) * amount,
        first.Blue + (second.Blue - first.Blue) * amount);

    // Both Android backgrounds and explicit surfaces use this geometry. Each
    // plane reaches the button edges; there are no narrow bands through the label.
    internal sealed record Plane(Point[] Vertices, Color Start, Color End, Point From, Point To, Color? Middle = null);

    internal static Plane[] CreatePlanes(Color fill, Color accent, bool secondary,
        bool lightMode, bool darkText)
    {
        Color Ink(string hex)
        {
            var sample = Color.FromArgb(hex);
            var anchor = secondary ? accent : fill;
            var reference = Color.FromArgb(secondary ? "#A668FF" : "#35E6E9");
            return new Color(Math.Clamp(sample.Red * anchor.Red / reference.Red, 0, 1),
                Math.Clamp(sample.Green * anchor.Green / reference.Green, 0, 1),
                Math.Clamp(sample.Blue * anchor.Blue / reference.Blue, 0, 1));
        }
        Plane Layer(Point[] points, string start, string end, Point from, Point to) =>
            new(points, Ink(start), Ink(end), from, to);
        Point tl = new(0, 0), tr = new(1, 0), bl = new(0, 1), br = new(1, 1);
        if (lightMode)
        {
            Color Tone(Color color, Color tint, float amount) => new(
                color.Red + (tint.Red - color.Red) * amount,
                color.Green + (tint.Green - color.Green) * amount,
                color.Blue + (tint.Blue - color.Blue) * amount,
                color.Alpha);

            var direction = darkText ? Colors.White : Colors.Black;
            var baseColor = secondary ? fill : Tone(fill, direction, darkText ? 0.16f : 0.1f);
            var facet = secondary && darkText ? accent : direction;
            Point lightCrossing = new(0.48, 0.52);
            return [
                new Plane([tl, tr, br, bl], baseColor, baseColor, tl, br),
                new Plane([tl, tr, lightCrossing], Tone(baseColor, facet, 0.04f),
                    Tone(baseColor, facet, 0.12f), tl, tr),
                new Plane([tl, lightCrossing, bl], Tone(baseColor, facet, 0.1f),
                    Tone(baseColor, facet, 0.03f), tl, bl),
                new Plane([bl, lightCrossing, br], Tone(baseColor, facet, 0.14f),
                    Tone(baseColor, facet, 0.06f), bl, br),
                new Plane([tr, br, lightCrossing], Tone(baseColor, facet, 0.08f),
                    Tone(baseColor, facet, 0.02f), tr, br)
            ];
        }

        if (secondary)
            return [
                Layer([tl, tr, br, bl], "#0B224C", "#2A2257", tl, tr),
                Layer([tl, br, bl], "#203E73", "#10244E", tl, br),
                new Plane([new(0, 0.96), new(1, -0.42), new(1, 0.12), new(0, 1.78)],
                    Ink("#57318E"), Ink("#59318F"), bl, tr, Ink("#382467")),
                // Light passes through the crossing surfaces instead of ending
                // abruptly at their edges. Keep the centre calm for the label.
                new Plane([tl, tr, br, bl], accent.WithAlpha(0.02f), accent.WithAlpha(0.16f),
                    bl, tr, accent.WithAlpha(0.04f)),
                new Plane([tl, br, new(1, 0.68), new(0, -0.32)],
                    Ink("#729FE7").WithAlpha(0.14f), Ink("#729FE7").WithAlpha(0),
                    tl, br, Ink("#729FE7").WithAlpha(0.05f)),
                new Plane([tl, tr, br, bl], Colors.Black.WithAlpha(0), Colors.Black.WithAlpha(0.12f),
                    tl, bl, Colors.Black.WithAlpha(0))
            ];
        Point crossing = new(0.48, 0.52);
        return [
            Layer([tl, tr, br, bl], "#2ADDDC", "#2ADDDC", tl, br),
            Layer([tl, tr, crossing], "#62FAF5", "#28DCD9", tl, tr),
            Layer([tl, crossing, bl], "#45E7E8", "#24DDDC", tl, bl),
            Layer([bl, crossing, br], "#00BFC2", "#3FF5EF", bl, br),
            Layer([tr, br, crossing], "#00BDC0", "#2FE5E3", tr, br),
            new Plane([tl, br, new(1, 0.65), new(0, -0.35)],
                Colors.White.WithAlpha(0.02f), Colors.White.WithAlpha(0.06f),
                tl, br, Colors.White.WithAlpha(0.14f)),
            new Plane([tl, tr, br, bl], Colors.White.WithAlpha(0.13f), Colors.White.WithAlpha(0),
                tl, bl, Colors.White.WithAlpha(0.015f)),
            new Plane([tl, tr, br, bl], Colors.Black.WithAlpha(0), Colors.Black.WithAlpha(0.045f),
                tl, bl, Colors.Black.WithAlpha(0))
        ];
    }

    private static partial void ApplyPlatform(Button button, Color background, Color upperPlane,
        Color lowerPlane, bool isSecondary, bool lightMode, bool darkText);

#if ANDROID
    private static partial void ApplyPlatform(Button button, MauiColor background, MauiColor upperPlane,
        MauiColor lowerPlane, bool isSecondary, bool lightMode, bool darkText)
    {
        if (button.Handler?.PlatformView is not View nativeButton)
            return;

        var density = nativeButton.Resources?.DisplayMetrics?.Density ?? 1f;
        var radius = Math.Max(0, button.CornerRadius) * density;
        var borderWidth = (float)Math.Max(0, button.BorderWidth) * density;
        var art = new PlaneDrawable(background, upperPlane, lowerPlane,
            button.BorderColor, borderWidth, radius, isSecondary, lightMode, darkText);
        var mask = new GradientDrawable();
        mask.SetColor(NativeColor.White);
        mask.SetCornerRadius(radius);
        var rippleColor = NativeColor.Argb(42, 255, 255, 255);

        nativeButton.BackgroundTintList = null;
        nativeButton.Background = new RippleDrawable(ColorStateList.ValueOf(rippleColor), art, mask);
    }

    private sealed class PlaneDrawable : Drawable
    {
        private readonly MauiColor _background;
        private readonly MauiColor _upper;
        private readonly MauiColor _lower;
        private readonly MauiColor _border;
        private readonly float _borderWidth;
        private readonly float _radius;
        private readonly bool _isSecondary;
        private readonly bool _lightMode;
        private readonly bool _darkText;
        private readonly Paint _paint = new(PaintFlags.AntiAlias);
        private int _alpha = 255;

        public PlaneDrawable(MauiColor background, MauiColor upper, MauiColor lower,
            MauiColor border, float borderWidth, float radius, bool isSecondary,
            bool lightMode, bool darkText)
        {
            _background = background;
            _upper = upper;
            _lower = lower;
            _border = border;
            _borderWidth = borderWidth;
            _radius = radius;
            _isSecondary = isSecondary;
            _lightMode = lightMode;
            _darkText = darkText;
        }

        public override void Draw(Canvas canvas)
        {
            var bounds = Bounds;
            var width = bounds.Width();
            var height = bounds.Height();
            if (width <= 0 || height <= 0)
                return;

            var rect = new RectF(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
            using var clip = new Path();
            clip.AddRoundRect(rect, _radius, _radius, Path.Direction.Cw!);
            var save = canvas.Save();
            canvas.ClipPath(clip);

            _paint.SetStyle(Paint.Style.Fill);
            _paint.Color = NativeColor.White;
            foreach (var plane in CreatePlanes(_background, _upper, _isSecondary,
                _lightMode, _darkText))
            {
                using var path = new Path();
                path.MoveTo(bounds.Left + (float)plane.Vertices[0].X * width,
                    bounds.Top + (float)plane.Vertices[0].Y * height);
                foreach (var point in plane.Vertices.Skip(1))
                    path.LineTo(bounds.Left + (float)point.X * width,
                        bounds.Top + (float)point.Y * height);
                path.Close();
                using var shader = new Android.Graphics.LinearGradient(
                    bounds.Left + (float)plane.From.X * width, bounds.Top + (float)plane.From.Y * height,
                    bounds.Left + (float)plane.To.X * width, bounds.Top + (float)plane.To.Y * height,
                    new[] { ToPlatform(plane.Start, _alpha).ToArgb(),
                        ToPlatform(plane.Middle ?? Mix(plane.Start, plane.End), _alpha).ToArgb(),
                        ToPlatform(plane.End, _alpha).ToArgb() },
                    new[] { 0f, 0.5f, 1f }, Shader.TileMode.Clamp!);
                _paint.SetShader(shader);
                canvas.DrawPath(path, _paint);
                _paint.SetShader(null);
            }
            canvas.RestoreToCount(save);

            if (_borderWidth > 0)
            {
                _paint.SetStyle(Paint.Style.Stroke);
                _paint.StrokeWidth = _borderWidth;
                _paint.Color = ToPlatform(_border, _alpha);
                var inset = _borderWidth / 2;
                canvas.DrawRoundRect(new RectF(rect.Left + inset, rect.Top + inset,
                    rect.Right - inset, rect.Bottom - inset), _radius, _radius, _paint);
            }
        }

        public override void SetAlpha(int alpha)
        {
            _alpha = alpha;
            InvalidateSelf();
        }

        public override void SetColorFilter(ColorFilter? colorFilter) { }

        public override int Opacity => -3;
    }

    private static NativeColor ToPlatform(MauiColor color, int alpha) => NativeColor.Argb(
        (int)Math.Round(color.Alpha * alpha),
        (int)Math.Round(color.Red * 255),
        (int)Math.Round(color.Green * 255),
        (int)Math.Round(color.Blue * 255));
#else
    private static partial void ApplyPlatform(Button button, Color background, Color upperPlane,
        Color lowerPlane, bool isSecondary, bool lightMode, bool darkText)
    {
        // Use the platform's normal button appearance outside Android.
    }
#endif

}

public sealed class InterlockingButtonSurface : GraphicsView, IDrawable
{
    public static readonly BindableProperty FillColorProperty = BindableProperty.Create(
        nameof(FillColor), typeof(Color), typeof(InterlockingButtonSurface), Colors.Transparent,
        propertyChanged: OnAppearanceChanged);
    public static readonly BindableProperty FirstPlaneColorProperty = BindableProperty.Create(
        nameof(FirstPlaneColor), typeof(Color), typeof(InterlockingButtonSurface), Colors.White,
        propertyChanged: OnAppearanceChanged);
    public static readonly BindableProperty SecondPlaneColorProperty = BindableProperty.Create(
        nameof(SecondPlaneColor), typeof(Color), typeof(InterlockingButtonSurface), Colors.Black,
        propertyChanged: OnAppearanceChanged);
    public static readonly BindableProperty OutlineColorProperty = BindableProperty.Create(
        nameof(OutlineColor), typeof(Color), typeof(InterlockingButtonSurface), Colors.Transparent,
        propertyChanged: OnAppearanceChanged);
    public static readonly BindableProperty OutlineWidthProperty = BindableProperty.Create(
        nameof(OutlineWidth), typeof(double), typeof(InterlockingButtonSurface), 0d,
        propertyChanged: OnAppearanceChanged);
    public static readonly BindableProperty CornerRadiusProperty = BindableProperty.Create(
        nameof(CornerRadius), typeof(double), typeof(InterlockingButtonSurface), 12d,
        propertyChanged: OnAppearanceChanged);
    public static readonly BindableProperty IsSecondaryProperty = BindableProperty.Create(
        nameof(IsSecondary), typeof(bool), typeof(InterlockingButtonSurface), false,
        propertyChanged: OnAppearanceChanged);

    public Color FillColor { get => (Color)GetValue(FillColorProperty); set => SetValue(FillColorProperty, value); }
    public Color FirstPlaneColor { get => (Color)GetValue(FirstPlaneColorProperty); set => SetValue(FirstPlaneColorProperty, value); }
    public Color SecondPlaneColor { get => (Color)GetValue(SecondPlaneColorProperty); set => SetValue(SecondPlaneColorProperty, value); }
    public Color OutlineColor { get => (Color)GetValue(OutlineColorProperty); set => SetValue(OutlineColorProperty, value); }
    public double OutlineWidth { get => (double)GetValue(OutlineWidthProperty); set => SetValue(OutlineWidthProperty, value); }
    public double CornerRadius { get => (double)GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }
    public bool IsSecondary { get => (bool)GetValue(IsSecondaryProperty); set => SetValue(IsSecondaryProperty, value); }

    public InterlockingButtonSurface()
    {
        Drawable = this;
        InputTransparent = true;
    }

    private static void OnAppearanceChanged(BindableObject bindable, object oldValue, object newValue) =>
        ((InterlockingButtonSurface)bindable).Invalidate();

    public void Draw(ICanvas canvas, Microsoft.Maui.Graphics.RectF dirtyRect)
    {
        var x = dirtyRect.X;
        var y = dirtyRect.Y;
        var width = dirtyRect.Width;
        var height = dirtyRect.Height;
        if (width <= 0 || height <= 0)
            return;

        var radius = (float)Math.Min(CornerRadius, height / 2);
        var clip = new PathF();
        clip.MoveTo(x + radius, y);
        clip.LineTo(x + width - radius, y);
        clip.QuadTo(x + width, y, x + width, y + radius);
        clip.LineTo(x + width, y + height - radius);
        clip.QuadTo(x + width, y + height, x + width - radius, y + height);
        clip.LineTo(x + radius, y + height);
        clip.QuadTo(x, y + height, x, y + height - radius);
        clip.LineTo(x, y + radius);
        clip.QuadTo(x, y, x + radius, y);
        clip.Close();

        canvas.SaveState();
        canvas.ClipPath(clip);
        var textColor = Application.Current?.Resources.TryGetValue(
            IsSecondary ? "ThemeTextColor" : "ThemeButtonTextColor", out var value) == true &&
            value is Color color ? color : Colors.Black;
        foreach (var plane in InterlockingButtonVisual.CreatePlanes(FillColor, FirstPlaneColor,
            IsSecondary, Application.Current?.UserAppTheme != AppTheme.Dark,
            InterlockingButtonVisual.IsDarkText(textColor)))
        {
            var path = new PathF();
            path.MoveTo(x + (float)plane.Vertices[0].X * width,
                y + (float)plane.Vertices[0].Y * height);
            foreach (var point in plane.Vertices.Skip(1))
                path.LineTo(x + (float)point.X * width, y + (float)point.Y * height);
            path.Close();
            canvas.SetFillPaint(new LinearGradientPaint(
                [new PaintGradientStop(0, plane.Start),
                 new PaintGradientStop(0.5f, plane.Middle ?? InterlockingButtonVisual.Mix(plane.Start, plane.End)),
                 new PaintGradientStop(1, plane.End)],
                plane.From, plane.To), dirtyRect);
            canvas.FillPath(path);
        }
        canvas.RestoreState();

        if (OutlineWidth > 0)
        {
            var inset = (float)OutlineWidth / 2;
            canvas.StrokeColor = OutlineColor;
            canvas.StrokeSize = (float)OutlineWidth;
            canvas.DrawRoundedRectangle(x + inset, y + inset, width - inset * 2,
                height - inset * 2, radius);
        }
    }
}


