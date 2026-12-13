using FindFix.Models;
namespace FindFix.Models.ViewModels
{
    public class AdminDashboardViewModel
    {
        public List<TechnicianRow> Technicians {get; set;} = new();
        public List<CustomerRow> Customers{get; set;} = new();

        /// <summary>Reviews a technician flagged for the admin team to look at.</summary>
        public List<ReportedReviewRow> ReportedReviews {get; set;} = new();
    }

    public class ReportedReviewRow
    {
        public int ReviewId {get; set;}
        public string TechnicianName {get; set;} = string.Empty;
        public string CustomerName {get; set;} = string.Empty;
        public int Rating {get; set;}
        public string Comment {get; set;} = string.Empty;
        public string ReportReason {get; set;} = string.Empty;
        public DateTime? ReportedAt {get; set;}
    }
    public class TechnicianRow
    {
        public int Id {get; set;}
        public string Name {get; set;} = string.Empty;
        public string Email {get; set;} = string.Empty;
        public string Phone {get; set;} = "";
        public string Services {get; set;} = "";
        public string Location {get; set;} = "";
        public double AverageRating {get; set;}
        public int ReviewCount {get; set;}
        public int JobsCompleted {get; set;}
        public int JobsLostOrDeclined {get; set;}
        public bool IsVerified {get; set;}
        public bool IsProfileComplete{get; set;}
         public DateTime Joined {get; set;}

        /// <summary>Certificates the technician uploaded, shown so verification is evidence-based.</summary>
        public List<QualificationRow> Qualifications {get; set;} = new();
    }

    public class QualificationRow
    {
        public string Title {get; set;} = string.Empty;
        public string Institution {get; set;} = string.Empty;
        public int? Year {get; set;}
        public string DocumentUrl {get; set;} = string.Empty;
        public bool HasDocument => !string.IsNullOrWhiteSpace(DocumentUrl);
    }
    public class CustomerRow
    {
        public int Id {get; set;}
        public string Name {get; set;} = string.Empty;
        public string Email {get; set;} = string.Empty;
        public string Location {get; set;} = "";
        public int JobsSent {get; set;}
        public int JobsCompleted {get; set;}
        public int ReviewLeft {get; set;}
        public DateTime? LastActivity {get; set;}
        public DateTime DateRegistered {get; set;}
 
    }
}