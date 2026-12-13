namespace FindFix.Models.ViewModels;
public class ReviewRow
{
    public int Rating {get; set;}
    public string? Comment {get; set;}
    public DateTime DateCreated {get; set;}
    public string CustomerName{get; set;} = "";
    public string? TechnicianReply {get; set;}
    public DateTime? ReplyDate {get; set;}
}