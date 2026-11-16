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
public class CareRequestsController : ControllerBase
{
    private readonly CommUnityDbContext _context;

    public CareRequestsController(CommUnityDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CareRequest>>> GetCareRequests()
    {
        return await _context.CareRequests.AsNoTracking().ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<CareRequest>> PostCareRequest(CareRequest careRequest)
    {
        careRequest.Id = 0;
        careRequest.RequesterEmail = User.FindFirstValue(ClaimTypes.Email)!;
        careRequest.DateCreated = DateTime.UtcNow;
        _context.CareRequests.Add(careRequest);
        _context.BadgeActivities.Add(new BadgeActivity
        {
            UserId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
            Kind = BadgeActivityKind.CareRequestPosted
        });
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetCareRequests), new { id = careRequest.Id }, careRequest);
    }
}
