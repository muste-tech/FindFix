namespace FindFix.Models;

/// <summary>
/// One message in the conversation attached to a job. Only the customer and the
/// technician on that job can read or post to the thread.
/// </summary>
public class JobMessage
{
    public int Id {get; set;}
    public int JobRequestId {get; set;}
    public JobRequest JobRequest {get; set;} = null!;

    /// <summary>The account that wrote it, so we know which side it came from.</summary>
    public string SenderUserId {get; set;} = string.Empty;
    public string SenderName {get; set;} = string.Empty;

    public string Body {get; set;} = string.Empty;
    public DateTime DateSent {get; set;} = DateTime.UtcNow;
    public bool ReadByRecipient {get; set;}
}
