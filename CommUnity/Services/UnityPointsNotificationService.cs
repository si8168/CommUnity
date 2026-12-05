using CommUnity.Shared.Models;
using CommUnity.Views;

namespace CommUnity.Services;

public static class UnityPointsNotificationService
{
    public const int DefaultStartingPoints = 0;
    public const int RainbowUnlockPoints = 180;
    public const int GalaxyUnlockPoints = 250;

    private const string GuestPointsKey = "CommUnity_GuestPoints";
    private const string UserBadgeKeyPrefix = "CommUnity_UserBadge_v2_";
    private const string PendingReasonKeyPrefix = "CommUnity_PendingPointsReason_v1_";

    private static string? GetPrimaryUserKey(int? userId, string? username)
    {
        if (userId is > 0)
            return $"id_{userId.Value}";
        if (!string.IsNullOrWhiteSpace(username))
            return $"user_{username.Trim().ToLowerInvariant()}";
        return null;
    }

    private static string GetScopeKey(User? user) =>
        GetPrimaryUserKey(user?.Id, user?.Username) ?? "guest";

    private static string BadgeStorageKey(string userKey) => $"{UserBadgeKeyPrefix}{userKey}";

    private static string PendingReasonStorageKey(string scopeKey) => $"{PendingReasonKeyPrefix}{scopeKey}";

    public static void SetPendingPointsReason(User? user, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return;

        Preferences.Default.Set(PendingReasonStorageKey(GetScopeKey(user)), reason.Trim());
    }

    public static string? ConsumePendingPointsReason(User? user)
    {
        string key = PendingReasonStorageKey(GetScopeKey(user));
        string? reason = Preferences.Default.Get<string?>(key, null);
        if (!string.IsNullOrWhiteSpace(reason))
        {
            Preferences.Default.Remove(key);
            return reason.Trim();
        }
        return null;
    }

    public static void NotifyPointsAwarded(User? user, int delta, string reason, string? targetRoute = null)
    {
        if (delta <= 0)
            return;

        string cleanReason = string.IsNullOrWhiteSpace(reason) ? "community activity" : reason.Trim();
        NotificationsPage.RecordForegroundPush(
            $"🔔 +{delta} Unity Points Added",
            $"You earned {delta} Unity Points from {cleanReason}.",
            targetRoute);
    }

    public static int GetBalanceForUser(User? user) => user is null
        ? Preferences.Default.Get(GuestPointsKey, DefaultStartingPoints)
        : Math.Max(0, user.PointsBalance);

    public static void SetBalanceForUser(User? user, int points)
    {
        int clamped = Math.Max(0, points);
        if (user is null)
            Preferences.Default.Set(GuestPointsKey, clamped);
        else
            user.PointsBalance = clamped;
    }

    public static bool HasRainbowUnlockedForUser(User? user) =>
        GetBalanceForUser(user) >= RainbowUnlockPoints;

    public static bool HasGalaxyUnlockedForUser(User? user) =>
        GetBalanceForUser(user) >= GalaxyUnlockPoints;

    public static int GetRequiredPointsForThemeName(string? themeName)
    {
        if (string.IsNullOrWhiteSpace(themeName))
            return 0;
        if (themeName.Contains("galaxy", StringComparison.OrdinalIgnoreCase))
            return GalaxyUnlockPoints;
        if (themeName.Contains("rainbow", StringComparison.OrdinalIgnoreCase))
            return RainbowUnlockPoints;
        return 0;
    }

    public static bool CanUseThemeForUser(User? user, string? themeName, out int requiredPoints)
    {
        requiredPoints = GetRequiredPointsForThemeName(themeName);
        return requiredPoints <= 0 || GetBalanceForUser(user) >= requiredPoints;
    }

    public static string GetEquippedBadgeForUser(User? user)
    {
        var userKey = GetPrimaryUserKey(user?.Id, user?.Username);
        if (userKey is null)
            return "NEIGHBOUR";

        string badge = Preferences.Default.Get(BadgeStorageKey(userKey), "NEIGHBOUR");
        if (badge == "RAINBOW" && !HasRainbowUnlockedForUser(user))
            return "NEIGHBOUR";
        if (badge == "GALAXY" && !HasGalaxyUnlockedForUser(user))
            return "NEIGHBOUR";
        return badge;
    }

    public static void SetEquippedBadgeForUser(User? user, string badge)
    {
        var userKey = GetPrimaryUserKey(user?.Id, user?.Username);
        if (userKey is null)
            return;

        string safeBadge = string.IsNullOrWhiteSpace(badge) ? "NEIGHBOUR" : badge;
        if (safeBadge == "RAINBOW" && !HasRainbowUnlockedForUser(user))
            safeBadge = "NEIGHBOUR";
        if (safeBadge == "GALAXY" && !HasGalaxyUnlockedForUser(user))
            safeBadge = "NEIGHBOUR";
        Preferences.Default.Set(BadgeStorageKey(userKey), safeBadge);
    }
}