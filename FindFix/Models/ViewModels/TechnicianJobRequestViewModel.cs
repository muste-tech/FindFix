using FindFix.Models;
namespace FindFix.Models.ViewModels;
public class TechnicianJobRequestViewModel
{
    public int Id {get; set;}
    public string CustomerName {get; set;}= string.Empty;
    public string ServiceName {get; set;}= string.Empty;
    public string Description {get; set;}= string.Empty;
    public string Location {get; set;}= string.Empty;
    public JobStatus Status ;
    public DateTime DateCreated {get; set;}
    public string? FaultPhotoUrl {get; set;}
    public string? CustomerPhotoUrl {get; set;}

    /// <summary>Messages in this job's conversation that the technician has not read.</summary>
    public int UnreadMessages {get; set;}

    /// <summary>Any messages at all, so the page can show "Messages" for quiet jobs.</summary>
    public int MessageCount {get; set;}

    /// <summary>Why the customer cancelled, when this job was cancelled.</summary>
    public string? CancellationNote {get; set;}
}