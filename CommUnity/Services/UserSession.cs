using CommUnity.Shared.Models;

namespace CommUnity;

public static class UserSession
{
    public static User? CurrentUser { get; private set; }
    private static int _generation;
    public static int Generation => Volatile.Read(ref _generation);
    public static bool IsGuest => CurrentUser is null;

    public static bool IsAdmin =>
        string.Equals(CurrentUser?.Role, "Admin", StringComparison.OrdinalIgnoreCase);

    public static bool IsVolunteerOrOrganizer =>
        IsAdmin ||
        string.Equals(CurrentUser?.Role, "Volunteer", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(CurrentUser?.Role, "Organizer", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(CurrentUser?.Role, "Community Organizer", StringComparison.OrdinalIgnoreCase);

    public static string RoleDisplayName => CurrentUser?.Role switch
    {
        null or "" => "Guest",
        "Standard" => "Standard Resident",
        "Volunteer" => "Volunteer",
        "Organizer" or "Community Organizer" => "Community Organizer",
        "Admin" => "Administrator",
        var role => role
    };

    public static void SignIn(User user)
    {
        CurrentUser = user;
        Interlocked.Increment(ref _generation);
    }

    public static void UpdateCurrentUser(User updatedUser)
    {
        CurrentUser = updatedUser;
    }

    public static void SignOut()
    {
        CurrentUser = null;
        Interlocked.Increment(ref _generation);
    }
}