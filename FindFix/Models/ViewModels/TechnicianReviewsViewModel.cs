using System.ComponentModel.DataAnnotations;
namespace FindFix.Models.ViewModels;

public class TechnicianReviewRow
{
    public int ReviewId {get; set;}
    public int Rating {get; set;}
    public string Comment {get; set;} = string.Empty;
    public DateTime DateCreated {get; set;}
    public string CustomerName {get; set;} = string.Empty;
    public string ServiceName {get; set;} = string.Empty;
    public int JobRequestId {get; set;}
    public string? TechnicianReply {get; set;}
    public DateTime? ReplyDate {get; set;}
    public bool IsReported {get; set;}
    public string? ReportReason {get; set;}
}
public class TechnicianReviewsViewModel
{
    public double AverageRating {get; set;}
    public int ReviewCount {get; set;}
    public int FiveStars {get; set;}
    public int FourStars {get; set;}
    public int ThreeStars {get; set;}
    public int TwoStars {get; set;}
    public int OneStar {get; set;}
    public List<TechnicianReviewRow> Reviews {get; set;} = new();
}
