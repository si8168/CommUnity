using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CommUnity.Api.Data;
using CommUnity.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Data;

namespace CommUnity.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ReportsController : ControllerBase
{
    private readonly CommUnityDbContext _context;

    public ReportsController(CommUnityDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<Report>>> GetReports()
    {
        return await _context.Reports
            .AsNoTracking()
            .Select(r => new Report
            {
                Id = r.Id,
                Title = r.Title,
                Description = r.Description,
                Category = r.Category,
                Location = r.Location,
                ImageUrl = r.ImageUrl != null && r.ImageUrl.StartsWith("data:") ? null : r.ImageUrl,
                Status = r.Status,
                UserId = r.UserId,
                Latitude = r.Latitude,
                Longitude = r.Longitude,
                DateSubmitted = r.DateSubmitted,
                DateCreated = r.DateCreated,
                Votes = r.Votes
            })
            .ToListAsync();
    }

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<Report>> GetReport(int id)
    {
        var report = await _context.Reports.FindAsync(id);
        return report is null ? NotFound() : report;
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult<Report>> PostReport(Report report)
    {
        try
        {
            report.Id = 0;
            report.Votes = 0;
            report.DateSubmitted = DateTime.UtcNow;

            _context.Reports.Add(report);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetReport), new { id = report.Id }, report);
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Database error: {ex.Message}");
        }
    }

    [HttpGet("{id:int}/vote")]
    public async Task<ActionResult<bool>> HasVoted(int id)
    {
        if (!await _context.Reports.AnyAsync(report => report.Id == id)) return NotFound();
        var email = User.FindFirstValue(ClaimTypes.Email)!;
        return await _context.ReportVotes.AnyAsync(vote => vote.ReportId == id && vote.VoterEmail == email);
    }

    [HttpPost("{id:int}/vote")]
    public async Task<IActionResult> AddVote(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var report = await _context.Reports.FindAsync(id);
        if (report is null) return NotFound();
        var email = User.FindFirstValue(ClaimTypes.Email)!;
        if (await _context.ReportVotes.AnyAsync(vote => vote.ReportId == id && vote.VoterEmail == email)) return Conflict();
        _context.ReportVotes.Add(new ReportVote { ReportId = id, VoterEmail = email, DateVotedUtcTicks = DateTime.UtcNow.Ticks });
        report.Votes++;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpDelete("{id:int}/vote")]
    public async Task<IActionResult> RemoveVote(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var report = await _context.Reports.FindAsync(id);
        if (report is null) return NotFound();
        var email = User.FindFirstValue(ClaimTypes.Email)!;
        var vote = await _context.ReportVotes.SingleOrDefaultAsync(vote => vote.ReportId == id && vote.VoterEmail == email);
        if (vote is null) return Conflict();
        _context.ReportVotes.Remove(vote);
        report.Votes = Math.Max(0, report.Votes - 1);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpGet("{id:int}/history")]
    public async Task<ActionResult<List<ReportStatusChange>>> GetHistory(int id)
    {
        if (!await _context.Reports.AnyAsync(report => report.Id == id)) return NotFound();
        return await _context.ReportStatusChanges.AsNoTracking()
            .Where(change => change.ReportId == id)
            .OrderByDescending(change => change.ChangedAtUtcTicks)
            .Take(50).ToListAsync();
    }

    public sealed record StatusUpdate(string Status);

    [HttpPut("{id:int}/status")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateStatus(int id, StatusUpdate update)
    {
        if (update.Status is not ("Active" or "In Progress" or "Resolved")) return BadRequest();
        var report = await _context.Reports.FindAsync(id);
        if (report is null) return NotFound();
        if (report.Status == update.Status) return Conflict();
        _context.ReportStatusChanges.Add(new ReportStatusChange
        {
            ReportId = id,
            PreviousStatus = report.Status,
            NewStatus = update.Status,
            ChangedByEmail = User.FindFirstValue(ClaimTypes.Email)!,
            ChangedAtUtcTicks = DateTime.UtcNow.Ticks
        });
        report.Status = update.Status;
        await _context.SaveChangesAsync();
        return NoContent();
    }
}