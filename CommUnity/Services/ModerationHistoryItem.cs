namespace CommUnity;

public sealed class ModerationHistoryItem
{
    public int Id { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public string TimestampLabel => CreatedAtUtc.ToLocalTime().ToString("g");
}
