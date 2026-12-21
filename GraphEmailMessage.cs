namespace EmailModule;

public class GraphEmailMessage
{
    public string Subject { get; set; }
    public string From { get; set; }
    public DateTimeOffset? ReceivedDateTime { get; set; }
    public string BodyPreview { get; set; }
    public bool IsRead { get; set; }
}
