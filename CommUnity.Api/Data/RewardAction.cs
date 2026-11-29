namespace CommUnity.Api.Data;

public sealed class RewardAction
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string ActionKey { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool HasRolled { get; set; }
    public Guid LastRequestId { get; set; }
    public int LastDelta { get; set; }
}
