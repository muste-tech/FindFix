using Microsoft.Win32.SafeHandles;

namespace FindFix.Models.ViewModels;
public class SearchViewModel
{
    public string? ServiceQuery {get; set;}
    public string? LocationQuery {get; set;}
    public List<TechnicianCardViewModel> Technicians {get; set;} = new();
    public List<string> States {get; set;} = new();
    public List<string> Areas {get; set;} = new();

    /// <summary>Every service on offer, grouped by category for the dropdown.</summary>
    public List<ServiceGroupViewModel> ServiceGroups {get; set;} = new();

    public string? SelectedState {get; set;}
    public string? SelectedAreas{get; set;}
   
}

public class ServiceGroupViewModel
{
    public string Category {get; set;} = string.Empty;
    public List<ServiceOptionViewModel> Services {get; set;} = new();
}
public class TechnicianCardViewModel
{
    public int Id {get; set;}
    public string FullName {get; set;} = string.Empty;
    public string Description {get; set;}= string.Empty;
    public string Location {get; set;} = string.Empty;
    public int YearsOfExperience {get; set;}
    public double AverageRating {get; set;}
    public int ReviewCount {get; set;}
    public string Services {get; set;} ="";
    public string ProfileImageUrl {get; set;} = string.Empty;
    public bool IsVerified {get; set;}
    public List<string> ServiceNames {get; set;} = new(); 
}