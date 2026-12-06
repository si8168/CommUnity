namespace CommUnity;

public sealed record NavigationDestination(string Label, string Route, string BarLabel);

public static class NavigationPinService
{
    private const string FirstPinKey = "Navigation.FirstPin";
    private const string SecondPinKey = "Navigation.SecondPin";

    public static IReadOnlyList<NavigationDestination> Destinations { get; } =
    [
        new("Map", "Map", "Map"),
        new("Messages", "Messages", "Messages"),
        new("Contacts", "Contacts", "Contacts"),
        new("Profile", "Profile", "Profile"),
        new("Notifications", "Notifications", "Alerts"),
        new("Care Requests", "CareRequests", "Care"),
        new("Volunteer Tasks", "VolunteerTasks", "Tasks"),
        new("About", "About", "About"),
        new("Admin Panel", "AdminPanel", "Admin"),
        new("Settings", "Settings", "Settings")
    ];

    private static readonly HashSet<string> GuestHiddenRoutes =
    [
        "Messages", "MessagesPage",
        "Notifications", "NotificationsPage",
        "CareRequests", "CareRequestsPage"
    ];

    public static IEnumerable<NavigationDestination> VisibleDestinations =>
        Destinations.Where(destination => IsAvailableToCurrentUser(destination.Route));

    public static bool IsAvailableToCurrentUser(string route) =>
        (route != "AdminPanel" || UserSession.IsAdmin) &&
        (!UserSession.IsGuest || !GuestHiddenRoutes.Contains(route));

    public static event EventHandler? PinsChanged;

    public static NavigationDestination FirstPin => GetSavedPin(FirstPinKey, "Map");
    public static NavigationDestination SecondPin => GetSavedPin(SecondPinKey,
        UserSession.IsGuest ? (FirstPin.Route == "About" ? "VolunteerTasks" : "About") : "Messages");

    public static void SetFirstPin(NavigationDestination destination) => SavePin(FirstPinKey, destination);
    public static void SetSecondPin(NavigationDestination destination) => SavePin(SecondPinKey, destination);

    private static NavigationDestination GetSavedPin(string key, string defaultRoute)
    {
        var route = Preferences.Default.Get(key, defaultRoute);
        return VisibleDestinations.FirstOrDefault(destination => destination.Route == route)
            ?? Destinations.First(destination => destination.Route == defaultRoute);
    }

    private static void SavePin(string key, NavigationDestination destination)
    {
        if (!Destinations.Contains(destination))
            throw new ArgumentException("The destination must be one of the available pages.", nameof(destination));

        if (Preferences.Default.Get(key, key == FirstPinKey ? "Map" : "Messages") == destination.Route)
            return;

        Preferences.Default.Set(key, destination.Route);
        PinsChanged?.Invoke(null, EventArgs.Empty);
    }
}
