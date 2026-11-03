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
}
