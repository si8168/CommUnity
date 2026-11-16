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
            .OrderByDescending(message => message.Timestamp)
            .ToListAsync();
    }

    [HttpGet("contacts")]
    public async Task<ActionResult<IEnumerable<object>>> GetContacts()
    {
        var email = User.FindFirstValue(ClaimTypes.Email)!;
        return await _context.Users
            .AsNoTracking()
            .Where(u => !u.IsDisabled && u.Email != email)
            .OrderBy(u => u.Username)
            .Select(u => new
            {
                u.Id,
                u.Username,
                u.Email,
                u.Role
            })
            .ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<Message>> PostMessage(Message message)
    {
        if (string.IsNullOrWhiteSpace(message.ReceiverEmail) || string.IsNullOrWhiteSpace(message.Content))
            return BadRequest("Recipient email and message content are required.");

        var receiverEmail = message.ReceiverEmail.Trim();
        var receiver = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email.ToLower() == receiverEmail.ToLower());

        if (receiver is null)
            return NotFound("Recipient user was not found.");

        message.Id = 0;
        message.SenderEmail = User.FindFirstValue(ClaimTypes.Email)!;
        message.ReceiverEmail = receiver.Email;
        message.Content = message.Content.Trim();
        message.Timestamp = DateTime.UtcNow;
        message.IsRead = false;

        _context.Messages.Add(message);
        _context.BadgeActivities.Add(new BadgeActivity
        {
            UserId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
            Kind = BadgeActivityKind.MessageSent
        });
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetMessages), new { id = message.Id }, message);
    }

    [HttpPut("read/{senderEmail}")]
    public async Task<IActionResult> MarkThreadAsRead(string senderEmail)
    {
        var myEmail = User.FindFirstValue(ClaimTypes.Email)!;
        var decodedSender = Uri.UnescapeDataString(senderEmail).Trim().ToLower();

        var unread = await _context.Messages
            .Where(m => m.ReceiverEmail == myEmail &&
                        m.SenderEmail.ToLower() == decodedSender &&
                        !m.IsRead)
            .ToListAsync();

        if (unread.Count > 0)
        {
            foreach (var msg in unread)
                msg.IsRead = true;
            await _context.SaveChangesAsync();
        }

        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteMessage(int id)
    {
        var myEmail = User.FindFirstValue(ClaimTypes.Email)!;
        var message = await _context.Messages.FindAsync(id);
        if (message is null)
            return NotFound();

        if (!string.Equals(message.SenderEmail, myEmail, StringComparison.OrdinalIgnoreCase))
            return Forbid();

        _context.Messages.Remove(message);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
