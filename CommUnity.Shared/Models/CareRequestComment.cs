namespace CommUnity.Shared.Models;

public class CareRequestComment
{
    public int Id { get; set; }
    public int CareRequestId { get; set; }
    public string AuthorEmail { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime DateCreated { get; set; } = DateTime.UtcNow;
}
