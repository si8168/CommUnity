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
    private static readonly int[] RewardOptions = [4, 2, 0, 0];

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

        // Repeated request with the same RequestId is idempotent.
        if (action?.LastRequestId == request.RequestId)
            return Ok(new RewardResult(user.PointsBalance, action.LastDelta, action.IsActive, false));

        action ??= new RewardAction { UserId = userId, ActionKey = request.ActionKey };
        bool firstAction = false;
        int delta = 0;

        if (request.IsActive && !action.IsActive)
        {
            if (!action.HasRolled)
            {
                if (request.ActionKey.StartsWith("task-complete:", StringComparison.Ordinal))
                {
                    int taskId = int.Parse(request.ActionKey["task-complete:".Length..]);
                    string? email = User.FindFirstValue(ClaimTypes.Email);
                    if (string.IsNullOrWhiteSpace(email) || !await database.VolunteerTasks.AnyAsync(
                            task => task.Id == taskId && task.Status == "Completed" &&
                                task.AssignedVolunteerEmail == email, cancellationToken))
                        return Forbid();
                }

                firstAction = true;
                delta = RewardOptions[Random.Shared.Next(RewardOptions.Length)];
                action.HasRolled = true;
            }
            action.IsActive = true;
        }
        else if (!request.IsActive && action.IsActive)
        {
            action.IsActive = false;
        }

        int previousBalance = user.PointsBalance;
        user.PointsBalance = (int)Math.Clamp((long)previousBalance + delta, 0, int.MaxValue);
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
            _ when isActive && key.StartsWith("report:", StringComparison.Ordinal)
                => key.Length > "report:".Length,
            _ when isActive && key.StartsWith("care:", StringComparison.Ordinal)
                => key.Length > "care:".Length,
            _ when isActive && key.StartsWith("volunteer:", StringComparison.Ordinal)
                => key.Length > "volunteer:".Length,
            _ when isActive && key.StartsWith("task-complete:", StringComparison.Ordinal)
                => int.TryParse(key["task-complete:".Length..], out int taskId) && taskId > 0,
            _ when isActive && key.StartsWith("pin:note-", StringComparison.Ordinal)
                => Guid.TryParseExact(key[9..], "N", out _),
            _ when key.StartsWith("bulletin:note-", StringComparison.Ordinal)
                => Guid.TryParseExact(key[14..], "N", out _),
            _ when isActive && key.StartsWith("bulletin:seed-", StringComparison.Ordinal)
                => key.Length > "bulletin:seed-".Length,
            _ when isActive && key.StartsWith("learning:learn-", StringComparison.Ordinal)
                => key.Length > "learning:learn-".Length,
            _ when isActive && key.StartsWith("event:event-", StringComparison.Ordinal)
                => key.Length > "event:event-".Length,
            _ => false
        };
    }
}
