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
public class MessagesController : ControllerBase
{
    private readonly CommUnityDbContext _context;

    public MessagesController(CommUnityDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<Message>>> GetMessages()
    {
        var email = User.FindFirstValue(ClaimTypes.Email)!;
        return await _context.Messages
            .AsNoTracking()
            .Where(message => message.SenderEmail == email || message.ReceiverEmail == email)
            .ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<Message>> PostMessage(Message message)
    {
        message.Id = 0;
        message.SenderEmail = User.FindFirstValue(ClaimTypes.Email)!;
        message.Timestamp = DateTime.UtcNow;
        _context.Messages.Add(message);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetMessages), new { id = message.Id }, message);
    }
}
