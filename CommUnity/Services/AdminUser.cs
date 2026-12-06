namespace CommUnity;

public sealed class AdminUser
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsDisabled { get; set; }
    public DateTime DateCreated { get; set; }
    public int PointsBalance { get; set; }
    public string PointsDisplay => $"{PointsBalance} Unity Points";
    public string StatusText => IsDisabled ? "Disabled" : "Active";
    public string StatusAction => IsDisabled ? "Enable account" : "Disable account";
    public string Initial => string.IsNullOrWhiteSpace(Username) ? "?" : Username[..1].ToUpperInvariant();
}
