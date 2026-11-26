using CommUnity.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace CommUnity.Api.Data;

public sealed record PointsChange(int Delta, int ExpectedBalance);

public static class PointBalances
{
    public static async Task<int?> TryAdjustAsync(
        CommUnityDbContext database, int userId, int expectedBalance, int delta,
        CancellationToken cancellationToken)
    {
        int nextBalance = (int)Math.Clamp((long)expectedBalance + delta, 0, int.MaxValue);
        int changed = await database.Users
            .Where(user => user.Id == userId && user.PointsBalance == expectedBalance)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.PointsBalance, nextBalance),
                cancellationToken);
        return changed == 1 ? nextBalance : null;
    }
}
