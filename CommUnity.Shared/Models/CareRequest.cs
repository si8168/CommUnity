using System.ComponentModel.DataAnnotations.Schema;

namespace CommUnity.Shared.Models;

public class CareRequest
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string RequesterEmail { get; set; } = string.Empty;
    [NotMapped]
    public string RequesterName { get; set; } = string.Empty;
    public string Status { get; set; } = "Open";
    public DateTime DateCreated { get; set; } = DateTime.UtcNow;

    // Nullable columns permit existing requests to remain valid after migration.
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}
