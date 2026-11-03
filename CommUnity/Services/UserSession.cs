using CommUnity.Shared.Models;

namespace CommUnity;
public static class UserSession
{
    public static User? CurrentUser { get; private set; }
    public static bool IsGuest => CurrentUser is null;

    public static void SignIn(User user) => CurrentUser = user;

    public static void SignOut() => CurrentUser = null;
}
