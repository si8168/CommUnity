namespace CommUnity.Shared.Models;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "Standard";
    public bool IsDisabled { get; set; }
    public DateTime DateCreated { get; set; } = DateTime.UtcNow;
    public string? FcmToken { get; set; }
    public bool PushNotificationsEnabled { get; set; } = true;
}