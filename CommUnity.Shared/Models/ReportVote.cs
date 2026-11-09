using SQLite;

// A user may vote for a report once. The composite unique index enforces it in SQLite.
public class ReportVote
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed("IX_ReportVote_Report_User", 1, Unique = true)]
    public int ReportId { get; set; }

    [Indexed("IX_ReportVote_Report_User", 2, Unique = true)]
    public string VoterEmail { get; set; } = string.Empty;

    public long DateVotedUtcTicks { get; set; }
}
