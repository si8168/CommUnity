namespace CommUnity.Shared.Models;

// Append-only log of administrator changes to the lifecycle of a report.
public class ReportStatusChange
{
    public int Id { get; set; }

    public int ReportId { get; set; }

    public string PreviousStatus { get; set; } = string.Empty;
    public string NewStatus { get; set; } = string.Empty;
    public string ChangedByEmail { get; set; } = string.Empty;
    public long ChangedAtUtcTicks { get; set; }
}
