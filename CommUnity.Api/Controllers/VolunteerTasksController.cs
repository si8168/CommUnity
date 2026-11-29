using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CommUnity.Api.Data;
using CommUnity.Api.Services;
using CommUnity.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace CommUnity.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class VolunteerTasksController : ControllerBase
{
    private readonly CommUnityDbContext _context;
    private readonly PushNotificationService _pushService;
    private readonly EmailService _emailService;
    private readonly ILogger<VolunteerTasksController> _logger;

    public VolunteerTasksController(
        CommUnityDbContext context,
        PushNotificationService pushService,
        EmailService emailService,
        ILogger<VolunteerTasksController> logger)
    {
        _context = context;
        _pushService = pushService;
        _emailService = emailService;
        _logger = logger;
    }

    private async Task<bool> IsOrganizerOrVolunteerAsync()
    {
        var email = User.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email)) return false;

        var role = await _context.Users
            .AsNoTracking()
            .Where(u => u.Email == email)
            .Select(u => u.Role)
            .FirstOrDefaultAsync();

        return string.Equals(role, "Volunteer", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(role, "Organizer", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(role, "Community Organizer", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);
    }

    private async Task NotifyStaffAsync(string title, string body, int taskId, string eventType, string excludeEmail)
    {
        var recipients = await _context.Users
            .AsNoTracking()
            .Where(u => !u.IsDisabled &&
                        u.Email != excludeEmail &&
                        (u.Role == "Organizer" || u.Role == "Community Organizer" || u.Role == "Admin"))
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.PushNotificationsEnabled,
                u.VolunteerTasksPushEnabled,
                u.VolunteerTasksEmailEnabled
            })
            .ToListAsync();

        foreach (var recipient in recipients)
        {
            if (recipient.PushNotificationsEnabled && recipient.VolunteerTasksPushEnabled)
            {
                await _pushService.SendToUserAsync(
                    recipientUserId: recipient.Id,
                    title: title,
                    body: body,
                    data: new Dictionary<string, string>
                    {
                        ["type"] = eventType,
                        ["taskId"] = taskId.ToString()
                    });
            }

            if (recipient.VolunteerTasksEmailEnabled && !string.IsNullOrWhiteSpace(recipient.Email))
            {
                try
                {
                    await _emailService.SendEmailAsync(recipient.Email, title, body);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send volunteer task email to {Email} for task {TaskId}",
                        recipient.Email, taskId);
                }
            }
        }
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<VolunteerTask>>> GetVolunteerTasks()
    {
        return await _context.VolunteerTasks.AsNoTracking().ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<VolunteerTask>> PostVolunteerTask(VolunteerTask volunteerTask)
    {
        if (!await IsOrganizerOrVolunteerAsync())
            return Forbid();

        volunteerTask.Id = 0;
        volunteerTask.CreatorEmail = User.FindFirstValue(ClaimTypes.Email)!;
        _context.VolunteerTasks.Add(volunteerTask);
        _context.BadgeActivities.Add(new BadgeActivity
        {
            UserId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
            Kind = BadgeActivityKind.VolunteerTaskPosted
        });
        await _context.SaveChangesAsync();

        var creatorEmail = User.FindFirstValue(ClaimTypes.Email);
        if (!string.IsNullOrWhiteSpace(creatorEmail))
        {
            var creator = await _context.Users
                .AsNoTracking()
                .Where(u => !u.IsDisabled && u.Email == creatorEmail)
                .Select(u => new
                {
                    u.Id,
                    u.Email,
                    u.PushNotificationsEnabled,
                    u.VolunteerTasksPushEnabled,
                    u.VolunteerTasksEmailEnabled
                })
                .FirstOrDefaultAsync();

            if (creator is not null && creator.Id > 0)
            {
                var taskLabel = string.IsNullOrWhiteSpace(volunteerTask.Title)
                    ? $"Volunteer task #{volunteerTask.Id}"
                    : $"'{volunteerTask.Title}' (#{volunteerTask.Id})";
                var body = $"{taskLabel} is now open for volunteers.";

                if (creator.PushNotificationsEnabled && creator.VolunteerTasksPushEnabled)
                {
                    await _pushService.SendToUserAsync(
                        recipientUserId: creator.Id,
                        title: "Volunteer Task Created",
                        body: body,
                        data: new Dictionary<string, string>
                        {
                            ["type"] = "task_created",
                            ["taskId"] = volunteerTask.Id.ToString()
                        });
                }

                if (creator.VolunteerTasksEmailEnabled && !string.IsNullOrWhiteSpace(creator.Email))
                {
                    try
                    {
                        await _emailService.SendEmailAsync(creator.Email, "Volunteer Task Created", body);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to send task creation email to {Email} for task {TaskId}",
                            creator.Email, volunteerTask.Id);
                    }
                }
            }
        }

        return CreatedAtAction(nameof(GetVolunteerTasks), new { id = volunteerTask.Id }, volunteerTask);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<VolunteerTask>> GetVolunteerTask(int id)
    {
        var task = await _context.VolunteerTasks.FindAsync(id);
        return task is null ? NotFound() : task;
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteVolunteerTask(int id)
    {
        if (id <= 0) return NotFound();
        var task = await _context.VolunteerTasks.FindAsync(id);
        if (task is null) return NotFound();

        var email = User.FindFirstValue(ClaimTypes.Email);
        var isAdmin = User.IsInRole("Admin");
        if (!isAdmin && (string.IsNullOrWhiteSpace(email) ||
            !string.Equals(task.CreatorEmail, email, StringComparison.OrdinalIgnoreCase)))
            return Forbid();

        _context.VolunteerTasks.Remove(task);
        if (isAdmin)
            _context.ModerationHistory.Add(new ModerationHistoryEntry
            {
                ActorUserId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
                ActorName = User.FindFirstValue(ClaimTypes.Name) ?? "Admin",
                Action = "Volunteer task deleted",
                Target = $"Volunteer task #{id}",
                Details = $"Deleted '{task.Title[..Math.Min(task.Title.Length, 900)]}'."
            });
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id:int}/claim")]
    public async Task<IActionResult> Claim(int id)
    {
        if (!await IsOrganizerOrVolunteerAsync())
            return Forbid();

        var email = User.FindFirstValue(ClaimTypes.Email)!;
        var changed = await _context.VolunteerTasks
            .Where(task => task.Id == id && task.Status == "Pending" && task.AssignedVolunteerEmail == "")
            .ExecuteUpdateAsync(update => update
                .SetProperty(task => task.AssignedVolunteerEmail, email)
                .SetProperty(task => task.Status, "In Progress"));

        if (changed == 1)
        {
            await NotifyStaffAsync(
                title: "Volunteer Task Claimed",
                body: $"{email} claimed task #{id}.",
                taskId: id,
                eventType: "task_claimed",
                excludeEmail: email);
            return NoContent();
        }

        return await _context.VolunteerTasks.AnyAsync(task => task.Id == id) ? Conflict() : NotFound();
    }

    [HttpPost("{id:int}/complete")]
    public async Task<IActionResult> Complete(int id)
    {
        if (!await IsOrganizerOrVolunteerAsync())
            return Forbid();

        var email = User.FindFirstValue(ClaimTypes.Email)!;
        var changed = await _context.VolunteerTasks
            .Where(task => task.Id == id && task.Status == "In Progress" && task.AssignedVolunteerEmail == email)
            .ExecuteUpdateAsync(update => update.SetProperty(task => task.Status, "Completed"));

        if (changed == 1)
        {
            await NotifyStaffAsync(
                title: "Volunteer Task Completed",
                body: $"{email} completed task #{id}.",
                taskId: id,
                eventType: "task_completed",
                excludeEmail: email);
            return NoContent();
        }

        return await _context.VolunteerTasks.AnyAsync(task => task.Id == id) ? Conflict() : NotFound();
    }
}
