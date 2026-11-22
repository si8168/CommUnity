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

    public VolunteerTasksController(CommUnityDbContext context, PushNotificationService pushService)
    {
        _context = context;
        _pushService = pushService;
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
            .Select(u => u.Id)
            .ToListAsync();

        foreach (var userId in recipients)
        {
            await _pushService.SendToUserAsync(
                recipientUserId: userId,
                title: title,
                body: body,
                data: new Dictionary<string, string>
                {
                    ["type"] = eventType,
                    ["taskId"] = taskId.ToString()
                });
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
            var creatorId = await _context.Users
                .AsNoTracking()
                .Where(u => !u.IsDisabled && u.Email == creatorEmail)
                .Select(u => u.Id)
                .FirstOrDefaultAsync();

            if (creatorId > 0)
            {
                var taskLabel = string.IsNullOrWhiteSpace(volunteerTask.Title)
                    ? $"Volunteer task #{volunteerTask.Id}"
                    : $"'{volunteerTask.Title}' (#{volunteerTask.Id})";

                await _pushService.SendToUserAsync(
                    recipientUserId: creatorId,
                    title: "Volunteer Task Created",
                    body: $"{taskLabel} is now open for volunteers.",
                    data: new Dictionary<string, string>
                    {
                        ["type"] = "task_created",
                        ["taskId"] = volunteerTask.Id.ToString()
                    });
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
