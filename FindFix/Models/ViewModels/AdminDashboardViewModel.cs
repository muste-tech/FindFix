using FindFix.Models;
namespace FindFix.Models.ViewModels
{
    public class AdminDashboardViewModel
    {
        public List<TechnicianRow> Technicians {get; set;} = new();
        public List<CustomerRow> Customers{get; set;} = new();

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