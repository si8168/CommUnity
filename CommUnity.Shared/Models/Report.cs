namespace CommUnity.Shared.Models;

public class Report
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? ImageUrl { get; set; }
    public DateTime DateCreated { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Pending";
    public int Votes { get; set; }
    public int UserId { get; set; }
}
