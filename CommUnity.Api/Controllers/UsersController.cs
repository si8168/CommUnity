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
}