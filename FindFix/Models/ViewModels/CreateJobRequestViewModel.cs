using System.ComponentModel.DataAnnotations;
namespace FindFix.Models.ViewModels; 

         public class CreateJobRequestViewModel
    {
       public int TechnicianId {get; set;}
       public string TechnicianName {get; set;} = string.Empty;
       public IFormFile? FaultPhoto{get; set;}
       [Required]
       public int ServiceId {get; set;}
       public List<ServiceOptionViewModel>AvailableServices {get; set;} = new();
        
        [Required]
        [StringLength (1000)]
        public string Description{get; set;} = string.Empty;
        [Required]
        [StringLength(255)]
        public string Location {get; set;} = string.Empty;

        /// <summary>Areas around FUTA, for the location dropdown.</summary>
        public List<string> Areas {get; set;} = new();

    }
