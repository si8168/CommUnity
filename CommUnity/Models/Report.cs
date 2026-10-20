using SQLite;

public class Report
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public int Votes { get; set; } = 0;
    public string Status { get; set; } = "Active"; // Active, In Progress, Resolved
    public DateTime DateSubmitted { get; set; } = DateTime.UtcNow;
}