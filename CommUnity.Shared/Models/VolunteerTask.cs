namespace CommUnity.Shared.Models;

public class VolunteerTask
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string Status { get; set; } = "Pending"; // Pending, In Progress, Completed
    public string AssignedVolunteerEmail { get; set; } = string.Empty;
    public string CreatorEmail { get; set; } = string.Empty;
    public DateTime DateScheduled { get; set; } = DateTime.UtcNow;
}
