using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CommUnity.Api.Data;
using CommUnity.Shared.Models;

namespace CommUnity.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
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
        return await _context.CareRequests.ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<CareRequest>> PostCareRequest(CareRequest careRequest)
    {
        _context.CareRequests.Add(careRequest);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetCareRequests), new { id = careRequest.Id }, careRequest);
    }
}