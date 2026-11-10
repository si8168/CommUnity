namespace CommUnity;

public sealed class ContentReportItem
{
    public int Id { get; set; }
    public int ReporterUserId { get; set; }
    public string SubjectType { get; set; } = string.Empty;
    public int SubjectId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string ResolutionNote { get; set; } = string.Empty;
    public bool IsOpen => Status == "Open";
    public string SubjectLabel => $"{SubjectType} #{SubjectId}";
    public string SubmittedLabel => $"Reported {CreatedAtUtc.ToLocalTime():g} · by member #{ReporterUserId}";
}
