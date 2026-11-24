using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CommUnity.Api.Data;
using CommUnity.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace CommUnity.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly CommUnityDbContext _context;

    public UsersController(CommUnityDbContext context)
    {
        _context = context;
    }

    [HttpGet("me")]
    public async Task<IActionResult> GetMe()
    {
        var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _context.Users.FindAsync(id);
        if (user is null) return NotFound();
        return Ok(new { user.Id, user.Username, user.Email, user.Role, user.DateCreated });
    }

    [HttpGet("me/badges")]
    public async Task<IActionResult> GetBadgeCounts(CancellationToken cancellationToken)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var counts = await _context.BadgeActivities
            .Where(activity => activity.UserId == userId && activity.Kind != BadgeActivityKind.LegacyReportSubmitted)
            .GroupBy(activity => activity.Kind)
            .Select(group => new { Kind = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Kind, group => group.Count, cancellationToken);

        // Match the map's coordinate bounds and its exclusion of the legacy (0, 0) default.
        var reportsSubmitted = await _context.Reports.CountAsync(report =>
            report.UserId == userId &&
            report.Latitude >= -90 && report.Latitude <= 90 &&
            report.Longitude >= -180 && report.Longitude <= 180 &&
            (report.Latitude != 0 || report.Longitude != 0), cancellationToken);

        return Ok(new
        {
            MessagesSent = counts.GetValueOrDefault(BadgeActivityKind.MessageSent),
            ReportsSubmitted = reportsSubmitted,
            CareRequestsPosted = counts.GetValueOrDefault(BadgeActivityKind.CareRequestPosted),
            VolunteerTasksPosted = counts.GetValueOrDefault(BadgeActivityKind.VolunteerTaskPosted),
            ReportsVotedOn = counts.GetValueOrDefault(BadgeActivityKind.ReportVotedOn)
        });
    }

    public sealed record UpdateProfileRequest(string? Username, string? CurrentPassword, string? NewPassword);

    [HttpPut("me")]
    public async Task<IActionResult> UpdateMe([FromBody] UpdateProfileRequest request)
    {
        var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _context.Users.FindAsync(id);
        if (user is null) return NotFound();

        if (!string.IsNullOrWhiteSpace(request.Username))
        {
            var trimmed = request.Username.Trim();
            if (trimmed.Length < 2 || trimmed.Length > 50)
                return BadRequest("Username must be between 2 and 50 characters.");

            var taken = await _context.Users
                .AnyAsync(u => u.Id != id && u.Username.ToLower() == trimmed.ToLower());
            if (taken)
                return Conflict("That username is already in use.");

            user.Username = trimmed;
        }

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            if (string.IsNullOrWhiteSpace(request.CurrentPassword) ||
                !PasswordHashing.Verify(request.CurrentPassword, user.PasswordHash, out _))
                return BadRequest("Current password is incorrect.");

            if (request.NewPassword.Length < 8)
                return BadRequest("New password must be at least 8 characters.");

            user.PasswordHash = PasswordHashing.Hash(request.NewPassword);
        }

        await _context.SaveChangesAsync();
        return Ok(new { user.Id, user.Username, user.Email, user.Role, user.DateCreated });
    }

    [HttpDelete("me")]
    public async Task<IActionResult> DeleteMe()
    {
        var id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _context.Users.FindAsync(id);
        if (user is null) return NotFound();

        _context.Users.Remove(user);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
