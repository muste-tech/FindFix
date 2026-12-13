
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
namespace FindFix.Models.ViewModels;
public class TechnicianProfileViewModel
{
   [Required]
   [StringLength(500)]
   public string Description {get; set;} = string.Empty;
   [Required]
   [StringLength(255)]
   public string Location {get; set;} = string.Empty;
   [Required]
   [Phone]
   [StringLength(20)]
   public string? PhoneNumber {get; set;}
   [Range(0, 60)]
   [Display (Name = "Year Of Experience")]
   public int YearsOfExperience {get; set;}
   public IFormFile? ProfilePhoto {get; set;}
   public string? ProfileImageUrl {get; set;}
   [Display (Name = "Services Offered")]
   public List<int> SelectedServiceIds {get; set;} = new();
   public List<ServiceOptionViewModel> AllServices {get; set;}= new();
   public List <QualificationInputViewModel> Qualifications {get; set;}= new();

    
}
public class ServiceOptionViewModel
{
   public int Id {get; set;}
   public string Name  {get; set;} = string.Empty;
   public string Category {get; set;} = string.Empty;
}
 public class QualificationInputViewModel
{
 
   public string? Title {get; set;}

   public string? Institution {get; set;} 
   public IFormFile? Document {get; set;}
   public string? DocumentUrl {get; set;} 
   [Range (1950, 2100, ErrorMessage = "Year must be between 1950 and 2100")]
   public int? Year {get; set;}
}