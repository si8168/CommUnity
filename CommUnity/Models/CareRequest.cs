namespace CommUnity.Models; 
using SQLite;

public class CareRequest
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty; // e.g., Food Parcel, Babysitting, Tutoring
    public string RequesterEmail { get; set; } = string.Empty;
    public string Status { get; set; } = "Open"; // Open, Claimed, Completed
    public DateTime DateCreated { get; set; } = DateTime.UtcNow;
}