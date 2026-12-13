namespace FindFix.Models;
public class Service
{
    public int Id {get; set;}
    public string Name {get; set;}= string.Empty;

    /// <summary>
    /// Group shown as an optgroup in dropdowns, e.g. "Home &amp; repairs".
    /// </summary>
    public string Category {get; set;} = string.Empty;

    /// <summary>
    /// Hidden services stay attached to old jobs and profiles but disappear from
    /// the pickers, so the catalogue can be tidied without losing history.
    /// </summary>
    public bool IsActive {get; set;} = true;
    
    public List<Technician>  Technicians{get; set;} = new();

}
