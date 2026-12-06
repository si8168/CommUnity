using System.Windows.Input;

namespace CommUnity.Controls;

public interface ITopBarActionPage
{
    string TopBarActionText { get; }
    ICommand TopBarActionCommand { get; }
}

public sealed class ProfileTitleView : Grid
{
    private readonly Label _username;
    private readonly HorizontalLogo _logo;
    private readonly Grid _pageActionHost;
    private readonly Button _pageActionButton;

    public ProfileTitleView()
    {
        HorizontalOptions = LayoutOptions.Fill;
        ColumnDefinitions = new ColumnDefinitionCollection
        {
            new ColumnDefinition(GridLength.Star),
            new ColumnDefinition(GridLength.Auto),
            new ColumnDefinition(GridLength.Auto)
        };

        _logo = new HorizontalLogo
        {
            Margin = new Thickness(4, 0, 0, 0)
        };
        Grid.SetColumn(_logo, 0);
        Children.Add(_logo);
        SizeChanged += (_, _) => UpdateLogoLayout();

        _pageActionHost = new Grid
        {
            IsVisible = false,
            WidthRequest = 130,
            HeightRequest = 44,
            Margin = new Thickness(0, 0, 4, 0)
        };
        _pageActionButton = new Button
        {
            IsVisible = false,
            VerticalOptions = LayoutOptions.Center
        };
        _pageActionHost.Children.Add(_pageActionButton);
        Grid.SetColumn(_pageActionHost, 1);
        Children.Add(_pageActionHost);

        var profileIcon = new NavigationIcon
        {
            Icon = "Profile",
            WidthRequest = 20,
            HeightRequest = 20,
            InputTransparent = true
        };
        profileIcon.SetDynamicResource(NavigationIcon.IconColorProperty, "ThemeTextColor");

        _username = new Label
        {
            FontSize = 13,
            FontFamily = "OpenSansSemibold",
            MaxLines = 1,
            LineBreakMode = LineBreakMode.TailTruncation,
            VerticalTextAlignment = TextAlignment.Center,
            InputTransparent = true
        };
        _username.SetDynamicResource(Label.TextColorProperty, "ThemeTextColor");

        var buttonContent = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 6,
            Padding = new Thickness(10, 5),
            MaximumWidthRequest = 160
        };
        
        buttonContent.Children.Add(_username);
        Grid.SetColumn(profileIcon, 1);
        buttonContent.Children.Add(profileIcon);

        var button = new Border
        {
            Content = buttonContent,
            StrokeThickness = 1,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle
            {
                CornerRadius = new CornerRadius(18)
            },
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.End,
            Margin = new Thickness(8, 0, 4, 0)
        };
        button.SetDynamicResource(Border.BackgroundColorProperty, "ThemeProfileBackgroundColor");
        button.SetDynamicResource(Border.StrokeProperty, "ThemeBorderBrush");
        button.GestureRecognizers.Add(new TapGestureRecognizer
        {
            Command = new Command(async () => await Shell.Current.GoToAsync("//Profile"))
        });
        Grid.SetColumn(button, 2);
        Children.Add(button);
    }

    public void Refresh(ITopBarActionPage? actionPage = null)
    {
        _username.Text = UserSession.CurrentUser?.Username is { Length: > 0 } username
            ? username
            : "Guest";
        _pageActionHost.IsVisible = actionPage is not null;
        _pageActionButton.IsVisible = actionPage is not null;
        _pageActionButton.IsEnabled = !UserSession.IsGuest;
        _pageActionButton.Text = actionPage?.TopBarActionText;
        _pageActionButton.Command = actionPage?.TopBarActionCommand;
        UpdateLogoLayout();
    }

    private void UpdateLogoLayout()
    {
        if (Width <= 0)
            return;

        const double reservedProfileWidth = 172;
        const double wordmarkWidth = 140;
        var actionWidth = _pageActionHost.IsVisible ? _pageActionHost.WidthRequest : 0;
        _logo.ShowWordmark = Width - actionWidth - reservedProfileWidth >= wordmarkWidth;
    }
}
