using Microsoft.Maui.Controls.Shapes;

namespace CommUnity.Controls;

// Made mostly with AI, lil bit too complicated for me
public sealed class RoundedTileToggle : ContentView
{
    public static readonly BindableProperty IsToggledProperty = BindableProperty.Create(
        nameof(IsToggled), typeof(bool), typeof(RoundedTileToggle), false,
        BindingMode.TwoWay, propertyChanged: (bindable, _, value) =>
        {
            var toggle = (RoundedTileToggle)bindable;
            toggle.UpdateAppearance(toggle.IsLoaded);
            toggle.Toggled?.Invoke(toggle, new ToggledEventArgs((bool)value));
        });

    public static readonly BindableProperty AccessibilityLabelProperty = BindableProperty.Create(
        nameof(AccessibilityLabel), typeof(string), typeof(RoundedTileToggle), "Toggle",
        propertyChanged: (bindable, _, _) => ((RoundedTileToggle)bindable).UpdateAccessibility());

    private readonly Border _track;
    private readonly Border _thumb;
    private readonly Button _button;
    private const double ThumbTravel = 32;
    private const string SlideAnimation = "ToggleSlide";

    public bool IsToggled
    {
        get => (bool)GetValue(IsToggledProperty);
        set => SetValue(IsToggledProperty, value);
    }

    public string AccessibilityLabel
    {
        get => (string)GetValue(AccessibilityLabelProperty);
        set => SetValue(AccessibilityLabelProperty, value);
    }

    public event EventHandler<ToggledEventArgs>? Toggled;

    public RoundedTileToggle()
    {
        WidthRequest = 74;
        HeightRequest = 48;
        HorizontalOptions = LayoutOptions.Start;
        VerticalOptions = LayoutOptions.Center;

        _track = new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(10) },
            StrokeThickness = 1
        };
        _track.SetDynamicResource(Border.StrokeProperty, "ThemeBorderColor");

        var grip = new BoxView
        {
            WidthRequest = 2,
            HeightRequest = 12,
            CornerRadius = 1,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };
        grip.SetDynamicResource(BackgroundColorProperty, "ToggleGripColor");

        _thumb = new Border
        {
            WidthRequest = 30,
            HeightRequest = 28,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(8) },
            StrokeThickness = 1,
            Content = grip,
            Shadow = new Shadow
            {
                Brush = Brush.Black,
                Opacity = 0.16f,
                Radius = 3,
                Offset = new Point(0, 1)
            }
        };
        _thumb.SetDynamicResource(BackgroundColorProperty, "ToggleThumbColor");
        _thumb.SetDynamicResource(Border.StrokeProperty, "ThemeBorderColor");

        // One native button provides keyboard activation and a single screen-reader
        // target; the decorative track and thumb do not intercept input.
        _button = new Button
        {
            Style = new Style(typeof(Button)),
            BackgroundColor = Colors.Transparent,
            BorderWidth = 0,
            CornerRadius = 10,
            Padding = 0,
            MinimumWidthRequest = 48,
            MinimumHeightRequest = 48
        };
        _button.Clicked += (_, _) =>
        {
            if (IsEnabled)
                IsToggled = !IsToggled;
        };

        // Position the thumb in layout coordinates. Android can reapply a view's
        // translation during page reattachment, moving a translated thumb twice.
        var visual = new AbsoluteLayout
        {
            WidthRequest = 68,
            HeightRequest = 34,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true,
            CascadeInputTransparent = true
        };
        AbsoluteLayout.SetLayoutBounds(_track, new Rect(0, 0, 68, 34));
        AbsoluteLayout.SetLayoutBounds(_thumb, new Rect(3, 3, 30, 28));
        visual.Children.Add(_track);
        visual.Children.Add(_thumb);

        var layout = new Grid();
        layout.Children.Add(visual);
        layout.Children.Add(_button);
        Content = layout;

        Loaded += (_, _) => UpdateAppearance(false);
        Unloaded += (_, _) => UpdateAppearance(false);
        UpdateAppearance(false);
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(IsEnabled) && _button is not null)
            UpdateAppearance(false);
    }

    private void UpdateAppearance(bool animate)
    {
        _track.SetDynamicResource(BackgroundColorProperty,
            IsToggled ? "ToggleOnColor" : "ToggleOffColor");
        _button.IsEnabled = IsEnabled;
        Opacity = IsEnabled ? 1 : 0.45;
        UpdateAccessibility();

        _thumb.AbortAnimation(SlideAnimation);
        var target = IsToggled ? ThumbTravel : 0;
        if (animate && IsEnabled)
        {
            new Animation(SetThumbPosition, AbsoluteLayout.GetLayoutBounds(_thumb).X - 3, target)
                .Commit(_thumb, SlideAnimation, length: 160, easing: Easing.CubicInOut);
        }
        else
        {
            SetThumbPosition(target);
        }
    }

    private void SetThumbPosition(double offset) =>
        AbsoluteLayout.SetLayoutBounds(_thumb, new Rect(3 + Math.Clamp(offset, 0, ThumbTravel), 3, 30, 28));

    private void UpdateAccessibility()
    {
        if (_button is not null)
            SemanticProperties.SetDescription(_button, $"{AccessibilityLabel}, {(IsToggled ? "on" : "off")}");
    }
}
