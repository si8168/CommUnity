using CommUnity.Api.Auth;
using CommUnity.Api.Data;
using CommUnity.Shared.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;

namespace CommUnity.Api.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("auth")]
public sealed class AuthController(
    CommUnityDbContext database,
    SessionStore sessions,
    EmailService emailService,
    ILogger<AuthController> logger) : ControllerBase
{
    public sealed record RegisterRequest(string Username, string Email, string Password);
    public sealed record LoginRequest(string Email, string Password);
    public sealed record UserProfile(int Id, string Username, string Email, string Role, DateTime DateCreated, int PointsBalance);
    public sealed record LoginResponse(string Token, UserProfile User);

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var email = request.Email?.Trim();
        var username = request.Username?.Trim();
        if (string.IsNullOrWhiteSpace(username) || username.Length > 100 ||
            string.IsNullOrWhiteSpace(email) || email.Length > 256 ||
            !System.Net.Mail.MailAddress.TryCreate(email, out var address) || address.Address != email ||
            string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            return BadRequest("Enter a valid name, email, and password of at least 8 characters.");

        if (await database.Users.AnyAsync(user => user.Email == email))
            return Conflict("An account with that email already exists.");

        database.Users.Add(new User
        {
            Username = username,
            Email = email,
            PasswordHash = PasswordHashing.Hash(request.Password),
            Role = "Standard"
        });
        await database.SaveChangesAsync();

        try
        {
            await emailService.SendEmailAsync(
                toEmail: email,
                subject: "Welcome to CommUnity!",
                body: $"Hi {username},\n\nWelcome to CommUnity! Your account ({email}) has been created and is ready to use.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to send welcome email to {Email} during registration", email);
        }

        return Ok();
    }

    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
            return Unauthorized();

        var email = request.Email.Trim();
        var user = await database.Users.FirstOrDefaultAsync(item => item.Email == email);
        if (user is null || user.IsDisabled || !PasswordHashing.Verify(request.Password, user.PasswordHash, out var needsUpgrade))
            return Unauthorized();

        if (needsUpgrade)
        {
            user.PasswordHash = PasswordHashing.Hash(request.Password);
            await database.SaveChangesAsync();
        }

        var token = await sessions.CreateAsync(user.Id, user.Email, user.Role);
        return new LoginResponse(token,
            new UserProfile(user.Id, user.Username, user.Email, user.Role, user.DateCreated, user.PointsBalance));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var header = Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            await sessions.RevokeAsync(header[7..].Trim());
        return NoContent();
    }
}
