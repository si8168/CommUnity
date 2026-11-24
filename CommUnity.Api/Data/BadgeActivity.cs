namespace CommUnity.Api.Data;

public enum BadgeActivityKind
{
    MessageSent = 1,
    LegacyReportSubmitted = 2,
    CareRequestPosted = 3,
    VolunteerTaskPosted = 4,
    ReportVotedOn = 5
}

public sealed class BadgeActivity
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public BadgeActivityKind Kind { get; set; }
    public int? ReportId { get; set; }
}
