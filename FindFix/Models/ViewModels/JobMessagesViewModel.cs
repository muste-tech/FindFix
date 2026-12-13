using FindFix.Models;

namespace FindFix.Models.ViewModels;

public class JobMessagesViewModel
{
    public int JobId {get; set;}
    public string CustomerName {get; set;} = string.Empty;
    public string? CustomerPhotoUrl {get; set;}
    public string TechnicianName {get; set;} = string.Empty;
    public string? TechnicianPhotoUrl {get; set;}
    public string ServiceName {get; set;} = string.Empty;
    public JobStatus Status {get; set;}
    public DateTime DateCreated {get; set;}
    public string Description {get; set;} = string.Empty;
    public string Location {get; set;} = string.Empty;

    /// <summary>True when the signed-in user is the technician on this job.</summary>
    public bool ViewerIsTechnician {get; set;}

    public List<JobMessageRow> Messages {get; set;} = new();

    public string NewMessage {get; set;} = string.Empty;

    public string StatusLabel => Status switch
    {
        JobStatus.pending => "Waiting for the technician",
        JobStatus.Accepted => "Accepted",
        JobStatus.InProgress => "In progress",
        JobStatus.Completed => "Completed",
        JobStatus.Declined => "Declined",
        JobStatus.Cancelled => "Cancelled",
        _ => Status.ToString()
    };

    public string StatusClass => Status switch
    {
        JobStatus.pending => "bg-warning text-dark",
        JobStatus.Accepted => "bg-info text-dark",
        JobStatus.InProgress => "bg-primary",
        JobStatus.Completed => "bg-success",
        JobStatus.Declined => "bg-danger",
        _ => "bg-secondary"
    };
}

public class JobMessageRow
{
    public int Id {get; set;}
    public string SenderName {get; set;} = string.Empty;
    public string Body {get; set;} = string.Empty;
    public DateTime DateSent {get; set;}
    public bool IsMine {get; set;}
}
