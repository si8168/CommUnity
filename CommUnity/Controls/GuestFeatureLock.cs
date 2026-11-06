namespace CommUnity.Controls;

public sealed class GuestFeatureLock : Border
{
    public static readonly BindableProperty DetailTextProperty = BindableProperty.Create(
        nameof(DetailText), typeof(string), typeof(GuestFeatureLock), string.Empty,
        propertyChanged: (bindable, _, value) =>
            ((GuestFeatureLock)bindable)._detailLabel.Text = (string)value);

    private readonly Label _detailLabel;

    public string DetailText
    {
        get => (string)GetValue(DetailTextProperty);
        set => SetValue(DetailTextProperty, value);
    }

    public GuestFeatureLock()
    {
        SetDynamicResource(BackgroundColorProperty, "ThemeLockOverlayColor");
        SetDynamicResource(StrokeProperty, "ThemeBorderBrush");
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle
        {
            CornerRadius = new CornerRadius(0)
        };
        Padding = new Thickness(16, 16);
        MinimumHeightRequest = 56;

        var icon = new NavigationIcon
        {
            Icon = "Lock",
            WidthRequest = 36,
            HeightRequest = 36,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true
        };
        icon.SetDynamicResource(NavigationIcon.IconColorProperty, "ThemeTextColor");

        var iconFrame = new Border
        {
            Content = icon,
            WidthRequest = 58,
            HeightRequest = 58,
            StrokeThickness = 1,
            HorizontalOptions = LayoutOptions.Center
        };
        iconFrame.SetDynamicResource(BackgroundColorProperty, "ThemeLockBadgeColor");
        iconFrame.SetDynamicResource(StrokeProperty, "ThemeBorderBrush");

        var message = new Label
        {
            Text = "Login to use this feature",
            FontSize = 16,
            FontFamily = "OpenSansSemibold",
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
            InputTransparent = true
        };
        message.SetDynamicResource(Label.TextColorProperty, "ThemeTextColor");

        _detailLabel = new Label
        {
            FontSize = 12,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
            InputTransparent = true
        };
        _detailLabel.SetDynamicResource(Label.TextColorProperty, "ThemeMutedTextColor");

        var content = new VerticalStackLayout
        {
            Spacing = 6,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        };
        content.Children.Add(iconFrame);
        content.Children.Add(message);
        content.Children.Add(_detailLabel);
        Content = content;
    }
}
