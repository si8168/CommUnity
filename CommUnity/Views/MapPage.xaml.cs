namespace CommUnity.Views;

public partial class MapPage : ContentPage
{
    private readonly DatabaseService _databaseService;

    public MapPage(DatabaseService databaseService)
    {
        InitializeComponent();
        _databaseService = databaseService;
    }
}