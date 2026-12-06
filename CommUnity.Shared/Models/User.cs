namespace CommUnity.Shared.Models;

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Role { get; set; } = "Standard";
    public bool IsDisabled { get; set; }
    public int PointsBalance { get; set; }
    public DateTime DateCreated { get; set; } = DateTime.UtcNow;
    public string? FcmToken { get; set; }
    public bool PushNotificationsEnabled { get; set; } = true;

    public bool MessagesPushEnabled { get; set; } = true;
    public bool MessagesEmailEnabled { get; set; } = true;

    public bool CareRequestsPushEnabled { get; set; } = true;
    public bool CareRequestsEmailEnabled { get; set; } = true;

    public bool VolunteerTasksPushEnabled { get; set; } = true;
    public bool VolunteerTasksEmailEnabled { get; set; } = true;

    public bool ReportsPushEnabled { get; set; } = true;
    public bool ReportsEmailEnabled { get; set; } = true;
}
