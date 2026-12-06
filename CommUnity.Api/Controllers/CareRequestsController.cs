using CommUnity.Api.Data;
using CommUnity.Api.Services;
using CommUnity.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System;
using System.Security.Claims;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;

namespace CommUnity.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class CareRequestsController : ControllerBase
{
    private readonly CommUnityDbContext _context;
    private readonly PushNotificationService _pushService;
    private readonly EmailService _emailService;
    private readonly ILogger<CareRequestsController> _logger;

    public CareRequestsController(
        CommUnityDbContext context,
        PushNotificationService pushService,
        EmailService emailService,
        ILogger<CareRequestsController> logger)
    {
        _context = context;
        _pushService = pushService;
        _emailService = emailService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CareRequest>>> GetCareRequests()
    {
        var requests = await _context.CareRequests.AsNoTracking().ToListAsync();
        await PopulateRequesterNamesAsync(requests);
        return requests;
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CareRequest>> GetCareRequest(int id)
    {
        var request = await _context.CareRequests.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
        if (request is not null) await PopulateRequesterNamesAsync([request]);
        return request is null ? NotFound() : request;
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteCareRequest(int id)
    {
        if (id <= 0) return NotFound();
        var request = await _context.CareRequests.FindAsync(id);
        if (request is null) return NotFound();

        var email = User.FindFirstValue(ClaimTypes.Email);
        var isAdmin = User.IsInRole("Admin");
        if (!isAdmin && (string.IsNullOrWhiteSpace(email) ||
            !string.Equals(request.RequesterEmail, email, StringComparison.OrdinalIgnoreCase)))
            return Forbid();

        _context.CareRequests.Remove(request);
        if (isAdmin)
            _context.ModerationHistory.Add(new ModerationHistoryEntry
            {
                ActorUserId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
                ActorName = User.FindFirstValue(ClaimTypes.Name) ?? "Admin",
                Action = "Care request deleted",
                Target = $"Care request #{id}",
                Details = $"Deleted '{request.Title[..Math.Min(request.Title.Length, 900)]}'."
            });
        await _context.SaveChangesAsync();
        return NoContent();
    }

    private async Task PopulateRequesterNamesAsync(IReadOnlyCollection<CareRequest> requests)
    {
        var emails = requests.Select(request => request.RequesterEmail)
            .Where(email => !string.IsNullOrWhiteSpace(email))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (emails.Length == 0) return;

        var users = await _context.Users.AsNoTracking()
            .Where(user => emails.Contains(user.Email))
            .Select(user => new { user.Email, user.Username }).ToListAsync();
        var names = users.GroupBy(user => user.Email, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Username,
                StringComparer.OrdinalIgnoreCase);
        foreach (var request in requests)
            request.RequesterName = names.TryGetValue(request.RequesterEmail, out var name) &&
                !string.IsNullOrWhiteSpace(name) ? name : "Community member";
    }

    [HttpGet("{id:int}/comments")]
    public async Task<ActionResult<IEnumerable<CareRequestComment>>> GetComments(int id)
    {
        if (!await _context.CareRequests.AnyAsync(item => item.Id == id)) return NotFound();
        return await _context.CareRequestComments.AsNoTracking()
            .Where(comment => comment.CareRequestId == id)
            .OrderBy(comment => comment.DateCreated).ThenBy(comment => comment.Id).ToListAsync();
    }

    public sealed record NewComment(string? Body);

    [HttpPost("{id:int}/comments")]
    public async Task<ActionResult<CareRequestComment>> PostComment(int id, NewComment input)
    {
        var body = input.Body?.Trim();
        if (string.IsNullOrWhiteSpace(body) || body.Length > 2000)
            return BadRequest("Enter a comment of up to 2000 characters.");

        var careRequest = await _context.CareRequests.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id);
        if (careRequest is null) return NotFound();

        var authorEmail = User.FindFirstValue(ClaimTypes.Email)!;
        var comment = new CareRequestComment
        {
            CareRequestId = id,
            AuthorEmail = authorEmail,
            Body = body,
            DateCreated = DateTime.UtcNow
        };
        _context.CareRequestComments.Add(comment);
        await _context.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(careRequest.RequesterEmail) &&
            !string.Equals(careRequest.RequesterEmail, authorEmail, StringComparison.OrdinalIgnoreCase))
        {
            var requester = await _context.Users
                .AsNoTracking()
                .Where(u => !u.IsDisabled && u.Email == careRequest.RequesterEmail)
                .Select(u => new
                {
                    u.Id,
                    u.Email,
                    u.PushNotificationsEnabled,
                    u.CareRequestsPushEnabled,
                    u.CareRequestsEmailEnabled
                })
                .FirstOrDefaultAsync();

            var commentBody = $"{authorEmail} commented on care request #{id}:\n\n{body}";
            if (requester is not null && requester.PushNotificationsEnabled && requester.CareRequestsPushEnabled)
            {
                try
                {
                    await _pushService.SendToUserAsync(
                        recipientUserId: requester.Id,
                        title: $"New comment on Care Request #{id}",
                        body: $"{authorEmail} commented on care request #{id}.",
                        data: new Dictionary<string, string>
                        {
                            ["type"] = "care_request_comment",
                            ["careRequestId"] = id.ToString()
                        });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send comment push notification for care request {CareRequestId}", id);
                }
            }

            if (requester is not null && requester.CareRequestsEmailEnabled && !string.IsNullOrWhiteSpace(requester.Email))
            {
                try
                {
                    await _emailService.SendEmailAsync(
                        toEmail: requester.Email,
                        subject: $"New comment on Care Request #{id}",
                        body: commentBody);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send comment email for care request {CareRequestId}", id);
                }
            }
        }

        return CreatedAtAction(nameof(GetComments), new { id }, comment);
    }

    public sealed record ChangeStatus(string? Status);

    [HttpPut("{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, ChangeStatus input)
    {
        if (input.Status is not ("Open" or "In Progress" or "Resolved"))
            return BadRequest("Choose Open, In Progress, or Resolved.");

        var request = await _context.CareRequests.FindAsync(id);
        if (request is null) return NotFound();
        if (!string.Equals(request.RequesterEmail, User.FindFirstValue(ClaimTypes.Email),
                StringComparison.OrdinalIgnoreCase)) return Forbid();

        request.Status = input.Status;
        await _context.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(request.RequesterEmail))
        {
            var requester = await _context.Users
                .AsNoTracking()
                .Where(u => !u.IsDisabled && u.Email == request.RequesterEmail)
                .Select(u => new
                {
                    u.Id,
                    u.Email,
                    u.PushNotificationsEnabled,
                    u.CareRequestsPushEnabled,
                    u.CareRequestsEmailEnabled
                })
                .FirstOrDefaultAsync();

            var statusBody = $"Your care request #{id} status is now '{request.Status}'.";
            if (requester is not null && requester.PushNotificationsEnabled && requester.CareRequestsPushEnabled)
            {
                try
                {
                    await _pushService.SendToUserAsync(
                        recipientUserId: requester.Id,
                        title: $"Care Request #{id} status: {request.Status}",
                        body: statusBody,
                        data: new Dictionary<string, string>
                        {
                            ["type"] = "care_request_status",
                            ["careRequestId"] = id.ToString(),
                            ["status"] = request.Status
                        });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send status push notification for care request {CareRequestId}", id);
                }
            }

            if (requester is not null && requester.CareRequestsEmailEnabled && !string.IsNullOrWhiteSpace(requester.Email))
            {
                try
                {
                    await _emailService.SendEmailAsync(
                        toEmail: requester.Email,
                        subject: $"Care Request #{id} status: {request.Status}",
                        body: statusBody);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send status email for care request {CareRequestId}", id);
                }
            }
        }

        return NoContent();
    }

    [HttpPost]
    public async Task<ActionResult<CareRequest>> PostCareRequest(CareRequest careRequest)
    {
        var nameIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(nameIdValue, out var userId) || userId <= 0)
        {
            return Unauthorized("Missing or invalid user identifier claim.");
        }

        var requesterEmail = User.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(requesterEmail))
        {
            return BadRequest("Authenticated user email is required.");
        }

        careRequest.Id = 0;
        careRequest.Title = careRequest.Title?.Trim() ?? string.Empty;
        careRequest.Description = careRequest.Description?.Trim() ?? string.Empty;
        careRequest.Category = string.IsNullOrWhiteSpace(careRequest.Category) ? "General" : careRequest.Category.Trim();
        careRequest.RequesterEmail = requesterEmail;
        careRequest.RequesterName = User.FindFirstValue(ClaimTypes.Name) ?? "Community member";
        careRequest.DateCreated = DateTime.UtcNow;
        careRequest.Status = "Open";

        try
        {
            _context.CareRequests.Add(careRequest);
            _context.BadgeActivities.Add(new BadgeActivity
            {
                UserId = userId,
                Kind = BadgeActivityKind.CareRequestPosted
            });
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save care request for user {UserId}", userId);
            return StatusCode(StatusCodes.Status500InternalServerError,
                $"Failed to save care request: {ex.InnerException?.Message ?? ex.Message}");
        }

        var helpers = await _context.Users
            .AsNoTracking()
            .Where(u => !u.IsDisabled &&
                        u.Email != careRequest.RequesterEmail &&
                        (u.Role == "Volunteer" || u.Role == "Organizer" || u.Role == "Community Organizer" || u.Role == "Admin"))
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.PushNotificationsEnabled,
                u.CareRequestsPushEnabled,
                u.CareRequestsEmailEnabled
            })
            .ToListAsync();

        var helperBody = $"{careRequest.RequesterEmail} posted a new care request.";
        foreach (var helper in helpers)
        {
            if (helper.PushNotificationsEnabled && helper.CareRequestsPushEnabled)
            {
                try
                {
                    await _pushService.SendToUserAsync(
                        recipientUserId: helper.Id,
                        title: "New Care Request",
                        body: helperBody,
                        data: new Dictionary<string, string>
                        {
                            ["type"] = "care_request",
                            ["careRequestId"] = careRequest.Id.ToString()
                        });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send push notification to helper {UserId}", helper.Id);
                }
            }

            if (helper.CareRequestsEmailEnabled && !string.IsNullOrWhiteSpace(helper.Email))
            {
                try
                {
                    await _emailService.SendEmailAsync(helper.Email, "New Care Request", helperBody);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send care request email to helper {Email}", helper.Email);
                }
            }
        }

        var requester = await _context.Users
            .AsNoTracking()
            .Where(u => !u.IsDisabled && u.Email == careRequest.RequesterEmail)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.PushNotificationsEnabled,
                u.CareRequestsPushEnabled,
                u.CareRequestsEmailEnabled
            })
            .FirstOrDefaultAsync();

        if (requester is not null && requester.Id > 0)
        {
            const string requesterBody = "Your care request has been shared with community helpers.";
            if (requester.PushNotificationsEnabled && requester.CareRequestsPushEnabled)
            {
                try
                {
                    await _pushService.SendToUserAsync(
                        recipientUserId: requester.Id,
                        title: "Care Request Posted",
                        body: requesterBody,
                        data: new Dictionary<string, string>
                        {
                            ["type"] = "care_request_submitted",
                            ["careRequestId"] = careRequest.Id.ToString()
                        });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send push confirmation to {UserId}", requester.Id);
                }
            }

            if (requester.CareRequestsEmailEnabled && !string.IsNullOrWhiteSpace(requester.Email))
            {
                try
                {
                    await _emailService.SendEmailAsync(requester.Email, "Care Request Posted", requesterBody);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send care request confirmation email to {Email}", requester.Email);
                }
            }
        }

        return CreatedAtAction(nameof(GetCareRequest), new { id = careRequest.Id }, careRequest);
    }
}
