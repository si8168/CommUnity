using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CommUnity.Api.Data;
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

    public VolunteerTasksController(CommUnityDbContext context)
    {
        _context = context;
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
        return changed == 1 ? NoContent() :
            await _context.VolunteerTasks.AnyAsync(task => task.Id == id) ? Conflict() : NotFound();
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
        return changed == 1 ? NoContent() :
            await _context.VolunteerTasks.AnyAsync(task => task.Id == id) ? Conflict() : NotFound();
    }
}
