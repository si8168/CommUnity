namespace CommUnity.Api.Data;

public sealed class ReportDeletion
{
    public int ReportId { get; set; }
    public long DeletedAtUtcTicks { get; set; }
}
