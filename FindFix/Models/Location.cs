namespace FindFix.Models;
public class Location
{
    public int Id {get; set;}
    public string Name {get; set;}= string.Empty;
    public bool isActive{get; set;} = true;
    public List<LocationArea> Areas {get; set;} = new();
}