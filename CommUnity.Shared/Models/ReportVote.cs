namespace CommUnity.Shared.Models;

// A user may vote for a report once. The composite unique index enforces it in SQLite.
public class ReportVote
{
    public int Id { get; set; }
    public int ReportId { get; set; }
    public string VoterEmail { get; set; } = string.Empty;
    public long DateVotedUtcTicks { get; set; }
}
