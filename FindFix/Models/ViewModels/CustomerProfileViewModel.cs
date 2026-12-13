using System.ComponentModel.DataAnnotations;
namespace FindFix.Models.ViewModels;

public class CustomerProfileViewModel
{
    [Required]
    [Display (Name = "Full name")]
    [StringLength(100)]
    public string FullName {get; set;} = string.Empty;

    [Display (Name = "Phone number")]
    [Phone]
    [StringLength(20)]
    public string? PhoneNumber {get; set;}

    [Required]
    [StringLength(255)]
    public string Location {get; set;} = string.Empty;

    public string? ProfileImageUrl {get; set;}
    public IFormFile? ProfilePhoto {get; set;}

    public List<string> States {get; set;} = new();
    public List<string> Areas {get; set;} = new();
    public string? SelectedState {get; set;}
}
