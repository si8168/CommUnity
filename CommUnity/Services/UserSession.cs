using CommUnity.Shared.Models;

namespace CommUnity;
public static class UserSession
{
    public static User? CurrentUser { get; private set; }
    public static bool IsGuest => CurrentUser is null;
    public static bool IsAdmin => string.Equals(CurrentUser?.Role, "Admin", StringComparison.Ordinal);

    public static void SignIn(User user) => CurrentUser = user;

    public static void SignOut() => CurrentUser = null;
}
