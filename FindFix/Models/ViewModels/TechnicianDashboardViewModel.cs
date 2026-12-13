using FindFix.Models;

namespace FindFix.Models.ViewModels;

/// <summary>
/// What the technician sees first: their numbers, the jobs that need an answer,
/// and a menu into the rest of their area.
/// </summary>
public class TechnicianDashboardViewModel
{
    public string FirstName {get; set;} = string.Empty;
    public string ProfileImageUrl {get; set;} = string.Empty;
    public string Location {get; set;} = string.Empty;
    public bool IsAvailable {get; set;}
    public bool IsVerified {get; set;}
    public bool IsProfileComplete {get; set;} = true;
    public double AverageRating {get; set;}
    public int ReviewCount {get; set;}

    public int PendingCount {get; set;}
    public int ActiveCount {get; set;}
    public int CompletedCount {get; set;}

    /// <summary>New requests, newest first - the first thing to act on.</summary>
    public List<TechnicianJobRow> LatestRequests {get; set;} = new();
    /// <summary>Accepted or in-progress jobs.</summary>
    public List<TechnicianJobRow> LatestActive {get; set;} = new();

    public SectionMenuViewModel Menu {get; set;} = new();
}

public class TechnicianJobRow
{
    public int Id {get; set;}
    public string CustomerName {get; set;} = string.Empty;
    public string? CustomerPhotoUrl {get; set;}
    public string ServiceName {get; set;} = string.Empty;
    public string Location {get; set;} = string.Empty;
    public DateTime DateCreated {get; set;}
    public JobStatus Status {get; set;}
}
