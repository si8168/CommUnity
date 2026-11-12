namespace CommUnity.Controls;

public partial class HorizontalLogo : ContentView
{
    public HorizontalLogo()
    {
        InitializeComponent();
    }

    public bool ShowWordmark
    {
        get => Wordmark.IsVisible;
        set => Wordmark.IsVisible = value;
    }
}
