namespace CommUnity.Views;

public partial class ContactsPage : ContentPage
{
    public ContactsPage()
    {
        InitializeComponent();
        ResourceList.ItemsSource = QuickResourceCatalog.Entries;
    }
}
