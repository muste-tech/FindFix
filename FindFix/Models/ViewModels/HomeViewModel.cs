using FindFix.Models;

namespace FindFix.Models.ViewModels;

/// <summary>
/// The home page works for everyone: a visitor, a customer looking for help,
/// or a technician looking for work. This model carries just enough about the
/// signed-in person to greet them and point them at their next step.
/// </summary>
public class HomeViewModel
{
    public bool IsAuthenticated {get; set;}
    public string FirstName {get; set;} = string.Empty;

    public bool IsCustomer {get; set;}
    public bool IsTechnician {get; set;}
    public bool IsAdmin {get; set;}

    /// <summary>Customer: jobs sent that are still waiting, accepted or in progress.</summary>
    public int OpenRequests {get; set;}
    /// <summary>Customer/technician: jobs accepted or in progress right now.</summary>
    public int ActiveJobs {get; set;}

    /// <summary>Technician: brand new requests that need an answer.</summary>
    public int PendingJobs {get; set;}
    public int CompletedJobs {get; set;}
    public bool ProfileComplete {get; set;} = true;
    public bool IsAvailable {get; set;}
    public double AverageRating {get; set;}
    public int ReviewCount {get; set;}

    /// <summary>Admin: technicians waiting to be verified.</summary>
    public int PendingVerifications {get; set;}

    /// <summary>Grouped services and areas, shared by the search box on this page.</summary>
    public List<ServiceGroupViewModel> ServiceGroups {get; set;} = new();
    public List<string> Areas {get; set;} = new();
}
