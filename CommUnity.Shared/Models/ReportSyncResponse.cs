namespace CommUnity.Shared.Models;

public sealed class ReportSyncResponse
{
    public long CursorUtcTicks { get; set; }
    public bool IsFullSnapshot { get; set; }
    public List<Report> Reports { get; set; } = new();
    public List<int> DeletedReportIds { get; set; } = new();
}
