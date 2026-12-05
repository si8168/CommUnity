using Microsoft.Maui.Graphics;

namespace CommUnity.Controls;

public sealed class NavigationIcon : GraphicsView
{
    public static readonly BindableProperty IconProperty = BindableProperty.Create(
        nameof(Icon), typeof(string), typeof(NavigationIcon), "More",
        propertyChanged: (bindable, _, _) => ((NavigationIcon)bindable).Invalidate());

    public static readonly BindableProperty IconColorProperty = BindableProperty.Create(
        nameof(IconColor), typeof(Color), typeof(NavigationIcon), Colors.White,
        propertyChanged: (bindable, _, _) => ((NavigationIcon)bindable).Invalidate());

    public string Icon
    {
        get => (string)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public Color IconColor
    {
        get => (Color)GetValue(IconColorProperty);
        set => SetValue(IconColorProperty, value);
    }

    public NavigationIcon()
    {
        Drawable = new NavigationIconDrawable(this);
    }

    private sealed class NavigationIconDrawable(NavigationIcon owner) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF dirtyRect) // Yea this ones all AI right here, i'd have no clue how to do it as good
        {
            canvas.SaveState();
            canvas.Translate(dirtyRect.X + (dirtyRect.Width - 24) / 2,
                             dirtyRect.Y + (dirtyRect.Height - 24) / 2);
            canvas.StrokeColor = owner.IconColor;
            canvas.FillColor = owner.IconColor;
            canvas.StrokeSize = 2;
            canvas.StrokeLineCap = LineCap.Round;

            switch (owner.Icon)
            {
                case "Search": // I mean you really think i'd be able to do this fancy drawing stuff myself? Hell nah man xd
                    canvas.DrawCircle(10, 10, 6);
                    canvas.DrawLine(14.5f, 14.5f, 21, 21);
                    break;
                case "Home":
                    canvas.DrawLine(2, 11, 12, 3);
                    canvas.DrawLine(12, 3, 22, 11);
                    canvas.DrawLine(5, 10, 5, 21);
                    canvas.DrawLine(19, 10, 19, 21);
                    canvas.DrawLine(5, 21, 10, 21);
                    canvas.DrawLine(14, 21, 19, 21);
                    canvas.DrawLine(10, 21, 10, 15);
                    canvas.DrawLine(14, 15, 14, 21);
                    canvas.DrawLine(10, 15, 14, 15);
                    break;
                case "Map":
                    var pin = new PathF();
                    pin.MoveTo(12, 22);
                    pin.CurveTo(9, 18, 5, 13, 5, 9);
                    pin.CurveTo(5, 5, 8, 2, 12, 2);
                    pin.CurveTo(16, 2, 19, 5, 19, 9);
                    pin.CurveTo(19, 13, 15, 18, 12, 22);
                    pin.Close();
                    canvas.DrawPath(pin);
                    canvas.DrawCircle(12, 9, 2.5f);
                    break;
                case "Messages":
                    canvas.DrawRoundedRectangle(2, 3, 20, 15, 5);
                    canvas.DrawLine(5, 18, 5, 22);
                    canvas.DrawLine(5, 22, 10, 18);
                    break;
                case "Contacts":
                    canvas.DrawRoundedRectangle(4, 2, 17, 20, 3);
                    canvas.DrawLine(2, 8, 5, 8);
                    canvas.DrawLine(2, 16, 5, 16);
                    canvas.DrawCircle(13, 9, 2.5f);
                    var shoulders = new PathF();
                    shoulders.MoveTo(8, 17);
                    shoulders.CurveTo(9, 12, 17, 12, 18, 17);
                    canvas.DrawPath(shoulders);
                    break;
                case "Profile":
                    canvas.DrawCircle(12, 7, 4);
                    var profile = new PathF();
                    profile.MoveTo(3, 22);
                    profile.CurveTo(3, 17, 7, 14, 12, 14);
                    profile.CurveTo(17, 14, 21, 17, 21, 22);
                    canvas.DrawPath(profile);
                    break;
                case "Lock":
                    var shackle = new PathF();
                    shackle.MoveTo(6, 10);
                    shackle.LineTo(6, 7);
                    shackle.CurveTo(6, 1, 18, 1, 18, 7);
                    shackle.LineTo(18, 10);
                    canvas.DrawPath(shackle);
                    canvas.DrawRoundedRectangle(4, 10, 16, 12, 2);
                    canvas.DrawCircle(12, 16, 1);
                    break;
                case "Notifications":
                    canvas.DrawLine(5, 18, 19, 18);
                    canvas.DrawLine(12, 2, 12, 4);
                    canvas.DrawLine(9, 21, 15, 21);
                    var bell = new PathF();
                    bell.MoveTo(6, 18);
                    bell.CurveTo(8, 15, 7, 12, 7, 10);
                    bell.CurveTo(7, 3, 17, 3, 17, 10);
                    bell.CurveTo(17, 12, 16, 15, 18, 18);
                    canvas.DrawPath(bell);
                    break;
                case "CareRequests":
                    var heart = new PathF();
                    heart.MoveTo(12, 21);
                    heart.CurveTo(8, 17, 2, 13, 2, 8);
                    heart.CurveTo(2, 2, 9, 1, 12, 6);
                    heart.CurveTo(15, 1, 22, 2, 22, 8);
                    heart.CurveTo(22, 13, 16, 17, 12, 21);
                    canvas.DrawPath(heart);
                    break;
                case "VolunteerTasks":
                    canvas.DrawRoundedRectangle(3, 3, 18, 18, 3);
                    canvas.DrawLine(7, 12, 10, 15);
                    canvas.DrawLine(10, 15, 17, 8);
                    break;
                case "About":
                    canvas.DrawCircle(12, 12, 10);
                    canvas.FillCircle(12, 7, 1.3f);
                    canvas.DrawLine(12, 11, 12, 17);
                    break;
                case "Settings":
                    canvas.DrawCircle(12, 12, 5);
                    canvas.DrawCircle(12, 12, 2);
                    for (var angle = 0; angle < 8; angle++)
                    {
                        var radians = angle * Math.PI / 4;
                        var x = (float)Math.Cos(radians);
                        var y = (float)Math.Sin(radians);
                        canvas.DrawLine(12 + x * 7, 12 + y * 7, 12 + x * 10, 12 + y * 10);
                    }
                    break;
                case "AdminPanel":
                    canvas.DrawRoundedRectangle(2, 3, 20, 18, 3);
                    canvas.DrawLine(2, 8, 22, 8);
                    canvas.FillCircle(6, 5.5f, 0.8f);
                    canvas.FillCircle(9, 5.5f, 0.8f);
                    canvas.DrawLine(6, 11, 10, 14);
                    canvas.DrawLine(10, 14, 6, 17);
                    canvas.DrawLine(12, 17, 18, 17);
                    break;
                default:
                    canvas.FillCircle(5, 12, 1.6f);
                    canvas.FillCircle(12, 12, 1.6f);
                    canvas.FillCircle(19, 12, 1.6f);
                    break;
            }

            canvas.RestoreState();
        }
    }
}
