namespace FindFix.Models.ViewModels;

/// <summary>
/// The small tab menu that sits at the top of every page inside a role's area,
/// so people can move between their pages without going back to the navbar.
/// </summary>
public class SectionMenuViewModel
{
    public List<SectionMenuItem> Items {get; set;} = new();

    /// <summary>Shown above the tabs, e.g. "Technician" so the area is obvious.</summary>
    public string SectionLabel {get; set;} = string.Empty;

    public bool HasItems => Items.Any();
}

public class SectionMenuItem
{
    public string Label {get; set;} = string.Empty;
    public string? Description {get; set;}
    public string Url {get; set;} = string.Empty;
    public bool IsActive {get; set;}
    /// <summary>Optional number shown as a badge, e.g. jobs waiting for an answer.</summary>
    public int? Count {get; set;}
}
