using System.Data;
using System.Security.Claims;
using CommUnity.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CommUnity.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/rewards")]
public sealed class RewardsController(CommUnityDbContext database) : ControllerBase
{
    public sealed record RewardRequest(string ActionKey, bool IsActive, Guid RequestId);
    public sealed record RewardResult(int PointsBalance, int Delta, bool IsActive, bool FirstAction);

    [HttpPost]
    public async Task<ActionResult<RewardResult>> Apply(RewardRequest request, CancellationToken cancellationToken)
    {
        if (request is null || request.RequestId == Guid.Empty || !IsValidAction(request.ActionKey, request.IsActive))
            return BadRequest("Invalid reward action.");

        int userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await using var transaction = await database.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        var user = await database.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null) return NotFound();

        var action = await database.RewardActions.SingleOrDefaultAsync(
            a => a.UserId == userId && a.ActionKey == request.ActionKey, cancellationToken);

        // A repeated request may mean the server committed but its response was lost.
        if (action?.LastRequestId == request.RequestId)
            return Ok(new RewardResult(user.PointsBalance, action.LastDelta, action.IsActive, false));

        action ??= new RewardAction { UserId = userId, ActionKey = request.ActionKey };
        bool firstAction = false;
        int rolledDelta = 0;

        if (request.IsActive && !action.IsActive)
        {
            if (!action.HasRolled)
            {
                firstAction = true;
                int roll = Random.Shared.Next(1, 101);
                rolledDelta = roll <= 65 ? Random.Shared.Next(2, 6)
                    : roll <= 82 ? -Random.Shared.Next(1, 3) : 0;
                action.HasRolled = true;
            }
            action.IsActive = true;
        }
        else if (!request.IsActive && action.IsActive)
        {
            rolledDelta = Random.Shared.Next(1, 101) <= 45
                ? -Random.Shared.Next(1, 4) : 0;
            action.IsActive = false;
        }

        int previousBalance = user.PointsBalance;
        user.PointsBalance = (int)Math.Clamp((long)previousBalance + rolledDelta, 0, int.MaxValue);
        action.LastDelta = user.PointsBalance - previousBalance;
        action.LastRequestId = request.RequestId;
        if (action.Id == 0)
            database.RewardActions.Add(action);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A simultaneous action can race the unique key. The client retries the same request.
            return Conflict("The reward action changed. Please try again.");
        }

        return Ok(new RewardResult(user.PointsBalance, action.LastDelta, action.IsActive, firstAction));
    }

    private static bool IsValidAction(string? key, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 120)
            return false;

        return key switch
        {
            "bulletin:note-fruit-swap" or "bulletin:note-tool-lend" or "bulletin:note-walk-meetup" => true,
            "learning:learn-books" or "learning:learn-tutoring" or "learning:learn-holidays" => true,
            "event:event-parkrun" or "event:event-compost" or "event:event-picnic" => true,
            _ when isActive && key.StartsWith("pin:note-", StringComparison.Ordinal)
                => Guid.TryParseExact(key[9..], "N", out _),
            _ when key.StartsWith("bulletin:note-", StringComparison.Ordinal)
                => Guid.TryParseExact(key[14..], "N", out _),
            _ => false
        };
    }
}
