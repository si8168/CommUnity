namespace CommUnity.Api.Data;

public sealed class UserSessionRecord
{
    public string TokenHash { get; set; } = string.Empty;
    public int UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
}
