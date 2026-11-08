using SQLite;

// Append-only log of administrator changes to the lifecycle of a report.
public class ReportStatusChange
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    [Indexed]
    public int ReportId { get; set; }

    public string PreviousStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public string ChangedByEmail { get; set; } = string.Empty;
    public long ChangedAtUtcTicks { get; set; }
}
