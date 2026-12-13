using System.ComponentModel.DataAnnotations;

namespace FindFix.Models.ViewModels;

public class SettingsViewModel
{
    [Display(Name = "Job notifications")]
    public bool NotificationsEnabled {get; set;} = true;

    /// <summary>False when the browser has blocked notifications, so we can explain why.</summary>
    public bool BrowserSupportsNotifications {get; set;} = true;
}
