using SQLite;

public class Message
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    public string SenderEmail { get; set; } = string.Empty;
    public string ReceiverEmail { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}