namespace FindFix.Models;

public class LocationArea
{
    public int Id{get; set;}
    public string Name{get; set;} = string.Empty;
    public bool isActive{get; set;} = true;
    public int LocationId {get; set;}
    public Location Location {get; set;} = null!;
}