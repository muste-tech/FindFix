using Microsoft.AspNetCore.Identity;
namespace FindFix.Models;
public class ApplicationUser : IdentityUser
{
    public string FullName {get; set;} = string.Empty;

    /// <summary>
    /// Whether this user wants job notifications pushed to their browser.
    /// Stored per account so the choice follows them between devices.
    /// </summary>
    public bool NotificationsEnabled {get; set;} = true;
}
