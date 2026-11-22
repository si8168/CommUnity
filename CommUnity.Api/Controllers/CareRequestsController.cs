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
public class CareRequestsController : ControllerBase
{
    private readonly CommUnityDbContext _context;
    private readonly PushNotificationService _pushService;

    public CareRequestsController(CommUnityDbContext context, PushNotificationService pushService)
    {
        _context = context;
        _pushService = pushService;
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
        await _context.SaveChangesAsync();

        var helpers = await _context.Users
            .AsNoTracking()
            .Where(u => !u.IsDisabled &&
                        u.Email != careRequest.RequesterEmail &&
                        (u.Role == "Volunteer" || u.Role == "Organizer" || u.Role == "Community Organizer" || u.Role == "Admin"))
            .Select(u => u.Id)
            .ToListAsync();

        foreach (var helperId in helpers)
        {
            await _pushService.SendToUserAsync(
                recipientUserId: helperId,
                title: "New Care Request",
                body: $"{careRequest.RequesterEmail} posted a new care request.",
                data: new Dictionary<string, string>
                {
                    ["type"] = "care_request",
                    ["careRequestId"] = careRequest.Id.ToString()
                });
        }

        var requesterId = await _context.Users
            .AsNoTracking()
            .Where(u => !u.IsDisabled && u.Email == careRequest.RequesterEmail)
            .Select(u => u.Id)
            .FirstOrDefaultAsync();

        if (requesterId > 0)
        {
            await _pushService.SendToUserAsync(
                recipientUserId: requesterId,
                title: "Care Request Posted",
                body: "Your care request has been shared with community helpers.",
                data: new Dictionary<string, string>
                {
                    ["type"] = "care_request_submitted",
                    ["careRequestId"] = careRequest.Id.ToString()
                });
        }

        return CreatedAtAction(nameof(GetCareRequests), new { id = careRequest.Id }, careRequest);
    }
}