namespace CommUnity.Shared.Models;

public class Report
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string Status { get; set; } = "Active";
    public int UserId { get; set; }

    // Required for MapPage pin plotting & LocationService
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    // Required for sorting & display in ReportsPage & ReportDetailsPage
    public DateTime DateSubmitted { get; set; } = DateTime.UtcNow;
    public DateTime DateCreated { get; set; } = DateTime.UtcNow;
    public int Votes { get; set; }
}