using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CommUnity.Api.Data;
using CommUnity.Shared.Models;

namespace CommUnity.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class VolunteerTasksController : ControllerBase
{
    private readonly CommUnityDbContext _context;

    public VolunteerTasksController(CommUnityDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<VolunteerTask>>> GetVolunteerTasks()
    {
        return await _context.VolunteerTasks.ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<VolunteerTask>> PostVolunteerTask(VolunteerTask volunteerTask)
    {
        _context.VolunteerTasks.Add(volunteerTask);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetVolunteerTasks), new { id = volunteerTask.Id }, volunteerTask);
    }
}