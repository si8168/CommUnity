using System.Text.Json;
using CommUnity.Shared.Models;

namespace CommUnity.Services;

public sealed record PendingPointsGrant(
    string Id,
    int Delta,
    string GrantedBy,
    DateTimeOffset CreatedAtUtc);

public static class UnityPointsNotificationService
{
    public const int DefaultStartingPoints = 140;
    public const int RainbowUnlockPoints = 180;
    public const int GalaxyUnlockPoints = 250;

    private const string GuestPointsKey = "CommUnity_GuestPoints";
    private const string UserBalancesKeyPrefix = "CommUnity_UserPoints_v2_";
    private const string PendingGrantsKeyPrefix = "CommUnity_PendingGrants_v2_";
    private const string UserBadgeKeyPrefix = "CommUnity_UserBadge_v2_";

    private static string? GetPrimaryUserKey(int? userId, string? username)
    {
        if (userId is > 0)
            return $"id_{userId.Value}";
        if (!string.IsNullOrWhiteSpace(username))
            return $"user_{username.Trim().ToLowerInvariant()}";
        return null;
    }

    private static string BalanceStorageKey(string userKey) => $"{UserBalancesKeyPrefix}{userKey}";
    private static string GrantsStorageKey(string userKey) => $"{PendingGrantsKeyPrefix}{userKey}";
    private static string BadgeStorageKey(string userKey) => $"{UserBadgeKeyPrefix}{userKey}";

    public static int GetBalanceForUser(User? user)
    {
        var userKey = GetPrimaryUserKey(user?.Id, user?.Username);
        if (userKey is null)
            return Preferences.Default.Get(GuestPointsKey, DefaultStartingPoints);

        string key = BalanceStorageKey(userKey);
        if (!Preferences.Default.ContainsKey(key))
        {
            Preferences.Default.Set(key, DefaultStartingPoints);
            return DefaultStartingPoints;
        }

        return Math.Max(0, Preferences.Default.Get(key, DefaultStartingPoints));
    }

    public static void SetBalanceForUser(User? user, int points)
    {
        int clamped = Math.Max(0, points);
        var userKey = GetPrimaryUserKey(user?.Id, user?.Username);
        if (userKey is null)
        {
            Preferences.Default.Set(GuestPointsKey, clamped);
            return;
        }

        Preferences.Default.Set(BalanceStorageKey(userKey), clamped);
    }

    public static int AdjustBalanceForUser(User? user, int delta)
    {
        int current = GetBalanceForUser(user);
        int updated = Math.Max(0, current + delta);
        SetBalanceForUser(user, updated);
        return updated;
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
        if (requiredPoints <= 0)
            return true;

        return GetBalanceForUser(user) >= requiredPoints;
    }

    /// <summary>
    /// Updates only the targeted member's balance and queues a pending notification
    /// strictly for that member.
    /// </summary>
    public static int GrantPointsFromAdmin(int targetUserId, string? targetUsername, int delta, string grantedBy)
    {
        var targetKey = GetPrimaryUserKey(targetUserId, targetUsername);
        if (targetKey is null)
            return DefaultStartingPoints;

        string balanceKey = BalanceStorageKey(targetKey);
        int existing = Preferences.Default.ContainsKey(balanceKey)
            ? Math.Max(0, Preferences.Default.Get(balanceKey, DefaultStartingPoints))
            : DefaultStartingPoints;

        int nextBalance = Math.Max(0, existing + delta);
        Preferences.Default.Set(balanceKey, nextBalance);

        var grant = new PendingPointsGrant(
            Guid.NewGuid().ToString("N"),
            delta,
            string.IsNullOrWhiteSpace(grantedBy) ? "Admin" : grantedBy.Trim(),
            DateTimeOffset.UtcNow);

        string grantsKey = GrantsStorageKey(targetKey);
        var list = ReadPendingGrants(grantsKey);
        list.Add(grant);
        WritePendingGrants(grantsKey, list);

        return nextBalance;
    }

    public static List<PendingPointsGrant> ConsumePendingGrantsForUser(User? user)
    {
        var userKey = GetPrimaryUserKey(user?.Id, user?.Username);
        if (userKey is null)
            return [];

        string grantsKey = GrantsStorageKey(userKey);
        var list = ReadPendingGrants(grantsKey);
        Preferences.Default.Remove(grantsKey);
        return list.OrderBy(g => g.CreatedAtUtc).ToList();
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

    private static List<PendingPointsGrant> ReadPendingGrants(string key)
    {
        string raw = Preferences.Default.Get(key, "[]");
        try
        {
            return JsonSerializer.Deserialize<List<PendingPointsGrant>>(raw) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static void WritePendingGrants(string key, List<PendingPointsGrant> grants)
    {
        Preferences.Default.Set(key, JsonSerializer.Serialize(grants));
    }
}