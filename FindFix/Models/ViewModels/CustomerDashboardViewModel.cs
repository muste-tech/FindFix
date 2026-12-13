namespace FindFix.Models.ViewModels;

public class CustomerDashboardViewModel
{
    public string FirstName {get; set;} = string.Empty;

    /// <summary>Services grouped by category for the filter dropdown.</summary>
    public List<ServiceGroupViewModel> ServiceGroups {get; set;} = new();

    /// <summary>Areas around campus for the location filter.</summary>
    public List<string> Areas {get; set;} = new();

    public List<int> SelectedServiceIds {get; set;} = new();
    public string? SelectedArea {get; set;}

    /// <summary>The page of technicians to show (keeps the dashboard quick).</summary>
    public List<TechnicianCardViewModel> Technicians {get; set;} = new();
    public int TotalCount {get; set;}
    public int Page {get; set;} = 1;
    public int TotalPages {get; set;} = 1;
    public int PageSize {get; set;} = 9;

    /// <summary>Jobs that are accepted or in progress, so the customer sees what is live.</summary>
    public List<ActiveJobViewModel> ActiveJobs {get; set;} = new();
    public int OpenRequests {get; set;}
}

public class ActiveJobViewModel
{
    public int JobId {get; set;}
    public string TechnicianName {get; set;} = string.Empty;
    public string? TechnicianPhotoUrl {get; set;}
    public string ServiceName {get; set;} = string.Empty;
    public string StatusLabel {get; set;} = string.Empty;
    public string StatusClass {get; set;} = "bg-secondary";
}
