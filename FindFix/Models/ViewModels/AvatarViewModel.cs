namespace FindFix.Models.ViewModels;

/// <summary>
/// Renders a person's profile picture as an oval avatar (or their initial when they have none).
/// </summary>
public class AvatarViewModel
{
    public string Name {get; set;} = string.Empty;
    public string? ImageUrl {get; set;}
    /// <summary>sm (44px), md (64px), lg (96px) or xl (132px).</summary>
    public string Size {get; set;} = "md";
}
