using CommUnity.Shared.Models;

namespace CommUnity;
public static class UserSession
{
    public static User? CurrentUser { get; private set; }
    private static int _generation;
    public static int Generation => Volatile.Read(ref _generation);
    public static bool IsGuest => CurrentUser is null;
    public static bool IsAdmin => string.Equals(CurrentUser?.Role, "Admin", StringComparison.Ordinal);

    public static void SignIn(User user)
    {
        CurrentUser = user;
        Interlocked.Increment(ref _generation);
    }

    public static void SignOut()
    {
        CurrentUser = null;
        Interlocked.Increment(ref _generation);
    }
}
