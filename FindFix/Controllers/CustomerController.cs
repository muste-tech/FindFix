using FindFix.Data;
using FindFix.Models;
using FindFix.Models.ViewModels;
using FindFix.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace FindFix.Controllers;

 public class CustomerController : Controller
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ImageServer _imageSaver;
    public readonly ILogger<CustomerController> _logger;
    
    public CustomerController (AppDbContext context,  UserManager<ApplicationUser> userManager, ImageServer imageServer, ILogger<CustomerController> logger )
    {
        _context = context;
        _userManager = userManager;
        _imageSaver = imageServer;
        _logger = logger;
    }
     [Authorize (Roles = "Customer")]
    public IActionResult Index ()
    {
         return View();
    }
     [Authorize (Roles = "Customer")]
    [HttpGet]
    public async Task<IActionResult> EditProfile(string? stateQuery)
    {
      var userId = _userManager.GetUserId(User);
      var customer = await _context.Customers.FirstOrDefaultAsync(c => c.UserId == userId);
      if (customer == null)
      {
        return NotFound();
      }
       var states = await _context.Locations
       .Where(l => l.isActive)
       .OrderBy(l => l.Name)
       .Select(l => l.Name)
       .ToListAsync();

    //   If the customer already has an area, find its state so the dropdown starts there
      var currentState = stateQuery;
      if(string.IsNullOrWhiteSpace(currentState) && !string.IsNullOrWhiteSpace(customer.Location))
        {
            currentState = await _context.LocationAreas
            .Where(a => a.Name == customer.Location)
            .Select(a => a.Location.Name)
            .FirstOrDefaultAsync();
        }
        var areas = new List<string>();  
        if (!string.IsNullOrWhiteSpace(currentState))
        {
            areas = await _context.LocationAreas
            .Where(a => a.isActive && a.Location.Name == currentState)
            .OrderBy(a => a.Name)
            .Select(a=> a.Name)
            .ToListAsync();
        }
        ViewBag.States =states;
        ViewBag.Areas = areas;
        ViewBag.SelectedState = currentState;
        return View(customer);
     
    }
     [Authorize (Roles = "Customer")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("EditProfile")]
    public async Task<IActionResult> EditProfilePost(string location)
    {
      var userId = _userManager.GetUserId(User);
      var customer = await _context.Customers.FirstOrDefaultAsync(c => c.UserId == userId);
      if (customer == null)
      {
        return NotFound();
      }
      if (string.IsNullOrWhiteSpace(location))
      {
        
      ModelState.AddModelError("location", "Please choose an area.");
       var states = await _context.Locations
       .Where(l => l.isActive)
       .OrderBy(l => l.Name)
       .Select(l => l.Name)
       .ToListAsync();

    //   If the customer already has an area, find its state so the dropdown starts there
      var currentState =  await _context.LocationAreas
            .Where(a => a.Name == customer.Location)
            .Select(a => a.Location.Name)
            .FirstOrDefaultAsync();
        
        var areas = new List<string>();  
        if (!string.IsNullOrWhiteSpace(currentState))
        {
            areas = await _context.LocationAreas
            .Where(a => a.isActive && a.Location.Name == currentState)
            .OrderBy(a => a.Name)
            .Select(a=> a.Name)
            .ToListAsync();
        }
        ViewBag.States =states;
        ViewBag.Areas = areas;
        ViewBag.SelectedState = currentState;
        return View(customer);
      } 
      customer.Location = location.Trim();
      await _context.SaveChangesAsync();

      TempData["Message"] = "Profile saved.";
      return RedirectToAction("Index");
    }
    [HttpGet]
    public async Task<IActionResult> Search (string? serviceQuery, string? stateQuery, string? areaQuery)
    {
        const double m =5;
        const double C = 4.0; 
        var states = await _context.Locations
        .Where(l => l.isActive)
        .OrderBy(l=>l.Name)
        .Select(l=>l.Name)
        .ToListAsync();
        var areas = new List <string>();
        if(!string.IsNullOrWhiteSpace(stateQuery))
        {
            areas = await _context.LocationAreas
            .Where(a=> a.isActive  && a.Location.Name == stateQuery)
            .OrderBy(a => a.Name)
            .Select(a=> a.Name)
            .ToListAsync();
        }
        var query =  _context.Technicians
        .Include(t =>t.User)
        .Include(t=> t.Services)
        .Where (t => t.IsAvailable && t.IsProfileComplete);
        if(!string.IsNullOrWhiteSpace(serviceQuery))
        {
            var ser = serviceQuery.ToLower();
            query = query
            .Where(t => t.Services.Any(s => s.Name.Contains(ser)));
        }
        if (!string.IsNullOrWhiteSpace(areaQuery))
        {
            var area = areaQuery.ToLower();
            query=query
            .Where(t=>t.Location != null && t.Location.ToLower()==area);
        }
       var technicians = await query
       .OrderByDescending(t =>((double)t.ReviewCount / (t.ReviewCount + m)) * t.AverageRating
       +(m/(t.ReviewCount + m)) *C).ToListAsync();
 
        var model = new SearchViewModel
        {
          
            Technicians = technicians.Select(t => new TechnicianCardViewModel
            {
                Id = t.Id,
                FullName = t.User.FullName,
                Description = t.Description,
                Location = t.Location,
                YearsOfExperience = t.YearsOfExperience,
                AverageRating = t.AverageRating,
                ReviewCount = t.ReviewCount,
                ProfileImageUrl = t.ProfileImageUrl,
                IsVerified = t.IsVerified,
                Services = string.Join(", ", t.Services.Select(s => s.Name))
            }).ToList(),
            ServiceQuery =serviceQuery,
           States = states,
           Areas = areas,
           SelectedState = stateQuery,
           SelectedAreas = areaQuery

        };
        return View (model);

        }
         
      public async Task<IActionResult> Details (int Id)
    {
        var technician = await _context.Technicians
        .Include(t => t.User)
        .Include (t => t.Services)
        .Include(t=>t.Qualifications)
        .FirstOrDefaultAsync (t => t.Id == Id && t.IsProfileComplete);
        if (technician == null)
        {
            return NotFound();
        }
        var reviews = await _context.Reviews
        .Include(r => r.Customer).ThenInclude(r=> r.User)
        .Where(r=> r.TechnicianId==technician.Id)
        .OrderByDescending(r => r.DateCreated)
        .Select(r=> new ReviewRow
        {
            Rating = r.Rating,
            Comment = r.Comment,
            DateCreated = r.DateCreated,
            CustomerName = r.Customer.User.FullName
        }).ToListAsync();
        ViewBag.Reviews = reviews;
        var model = new TechnicianDetailsViewModel
        {
            Id = technician.Id,
            FullName = technician.User.FullName,
            Description = technician.Description,
            Location = technician.Location,
            YearsOfExperience = technician.YearsOfExperience,
            AverageRatng = technician.AverageRating,
            ReviewCount = technician.ReviewCount,
            ProfileImageUrl = technician.ProfileImageUrl,
            IsVerified = technician.IsVerified,
            ServiceNames = technician.Services.Select(s=> s.Name).ToList(),
            Qualifications = technician.Qualifications.Select(q=> new QualificationDisplayViewModel
            {
                Title = q.Title ?? string.Empty,
                Institution = q.Institution ?? string.Empty,
                Year = q.Year
            }).ToList()
        };
        var userId = _userManager.GetUserId(User);
        var customer = await _context.Customers.FirstOrDefaultAsync(t=>t.UserId==userId);

        bool canSeePhone = customer != null && await _context.JobRequests.AnyAsync (j =>
        j.CustomerId == customer.Id &&
        j.TechnicianId == technician.Id &&
        (j.Status == JobStatus.Accepted||
        j.Status == JobStatus.InProgress ||
        j.Status == JobStatus.Completed));
        ViewBag.canSeePhone= canSeePhone;
        ViewBag.Phone = canSeePhone? technician.User.PhoneNumber : null;   
        return View(model);
    }
     [Authorize (Roles = "Customer")]
    [HttpGet]
     public async Task<IActionResult> RequestJob (int technicianId)
    {
        var technician = await _context.Technicians
        .Include(t=>t.User)
        .Include(t=>t.Services)
        .FirstOrDefaultAsync(t=> t.Id==technicianId && t.IsProfileComplete);
        if (technician == null)
        {
            return NotFound();
        }
        var model = new CreateJobRequestViewModel
        {
            TechnicianId = technician.Id,
            TechnicianName = technician.User.FullName,
            AvailableServices =technician.Services.Select(s => new ServiceOptionViewModel
            {
                Id = s.Id,
                Name = s.Name
            }).ToList()
        }; 
        return View (model);
   }
   [Authorize (Roles = "Customer")]
   [HttpPost]
   [ValidateAntiForgeryToken]
   public async Task <IActionResult> RequestJob (CreateJobRequestViewModel model)
    {
        var technician = await _context.Technicians
        .Include(t=> t.Services)
        .FirstOrDefaultAsync(t=> t.Id == model.TechnicianId);
        if(technician == null)
        {
            return NotFound();
        }
         model.AvailableServices = technician.Services.Select(s => new ServiceOptionViewModel
         {
             Id = s.Id,
             Name = s.Name
         }).ToList();
         if(!ModelState.IsValid)
        {
            return View(model);
        }
        // The customer may only pick a service this technician actually offers
        if (!technician.Services.Any(s => s.Id == model.ServiceId))
        {
            ModelState.AddModelError(nameof(model.ServiceId), "Please choose one of this technician's services.");
            return View(model);
        }
        var userId = _userManager.GetUserId(User);
        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.UserId == userId);
        if(customer== null)
        {
            return NotFound();
        }
        var JobRequest = new JobRequest
        {
            CustomerId = customer.Id,
            TechnicianId = technician.Id,
            ServiceId = model.ServiceId,
            Description = model.Description,
            Location = model.Location,
            Status = JobStatus.pending,
            DateCreated = DateTime.UtcNow
        };
        _context.JobRequests.Add(JobRequest);
        var photoPath = await _imageSaver.SaveAsync(model.FaultPhoto, "faults");
        if (photoPath != null)
        {
            JobRequest.FaultPhotoUrl= photoPath;
        }
        await _context.SaveChangesAsync();
        return RedirectToAction("MyRequests");
    }
    [HttpPost]
[ValidateAntiForgeryToken]
[Authorize(Roles = "Customer")]
public async Task<IActionResult> CancelRequest(int id)
{
    var userId = _userManager.GetUserId(User);
    var customer = await _context.Customers.FirstOrDefaultAsync(c => c.UserId == userId);
    if (customer == null)
    {
        return NotFound();
    }

    var jobRequest = await _context.JobRequests
        .FirstOrDefaultAsync(j => j.Id == id && j.CustomerId == customer.Id);
    if (jobRequest == null)
    {
        return NotFound();
    }

    if (jobRequest.Status != JobStatus.pending)
    {
        TempData["Message"] = "Only pending requests can be cancelled.";
        return RedirectToAction("MyRequests");
    }

    _context.JobRequests.Remove(jobRequest);
    await _context.SaveChangesAsync();

    TempData["Message"] = "Request cancelled.";
    return RedirectToAction("MyRequests");
}
     [Authorize (Roles = "Customer")]
    public async Task<IActionResult> MyRequests ()
    {
        var userId = _userManager.GetUserId(User);
        var customer = await _context.Customers.FirstOrDefaultAsync(c=> c.UserId == userId);
        if(customer == null)
        {
            return View (new List<JobRequest>());
        }
        var requests = await _context.JobRequests
        .Include(j => j.Technician).ThenInclude(t=> t.User)
        .Include(j => j.Service)
        .Where(j => j.CustomerId== customer.Id)
        .OrderByDescending (j=> j.DateCreated)
        .ToListAsync();
        return View(requests);
    }
     [Authorize (Roles = "Customer")]
   [HttpGet]
   public async Task<IActionResult> LeaveReview(int jobRequestId)
    {
        var userId = _userManager.GetUserId(User);
        var customer = await _context.Customers.FirstOrDefaultAsync(c=>c.UserId==userId);
        if (customer == null)
        {
            return NotFound();
        }
        var jobRequest = await _context.JobRequests
        .Include(j => j.Technician).ThenInclude(t=> t.User)
        .Include(j => j.Service)
         .Include (j=>j.Review)
         .FirstOrDefaultAsync(j => j.Id == jobRequestId && j.CustomerId==customer.Id);
         if (jobRequest == null)
         {
            return NotFound();
         }
         var model = new LeaveReviewViewModel
         {
             JobRequestId = jobRequest.Id,
             TechnicianName = jobRequest.Technician.User.FullName,
             ServiceName = jobRequest.Service.Name
         };
         return View(model);
    }
     [Authorize (Roles = "Customer")]
     [HttpPost]
     [ValidateAntiForgeryToken]
    public async Task<IActionResult> LeaveReview(LeaveReviewViewModel model)
    {
    
        var userId = _userManager.GetUserId(User);
        var customer = await _context.Customers.FirstOrDefaultAsync(j=>j.UserId==userId);
        if (customer == null)
        {
            _logger.LogWarning("LeaveReview: no customer row for the user{UserId}", userId);
            return NotFound();
        }
        var jobRequest = await _context.JobRequests
        .Include(j=>j.Technician).ThenInclude(t=>t.User)
        .Include(j=> j.Service)
        .Include(j=>j.Review)
        .FirstOrDefaultAsync(j => j.Id == model.JobRequestId && j.CustomerId == customer.Id);
        if (jobRequest == null  ) 
        {
            return NotFound();
        }
        if (jobRequest.Status != JobStatus.Completed )
        {
            ModelState.AddModelError("", "This job is not completed yet");
        }
        if (jobRequest.Review != null)
        {
           TempData["Message"] = "You have already reviewed this job";
           return RedirectToAction("MyRequests");
        }
        if (!ModelState.IsValid)
        {
            model.TechnicianName = jobRequest.Technician.User.FullName;
            model.ServiceName = jobRequest.Service.Name;
            return View(model);
        }
      
        var review = new Review
        {
            JobRequestId = jobRequest.Id,
            CustomerId = customer.Id,
            TechnicianId = jobRequest.TechnicianId,
            Rating = model.Rating,
            Comment = model.Comment,
            DateCreated = DateTime.UtcNow
        };
        _context.Reviews.Add(review);

        var technician = jobRequest.Technician;
          double oldTotal = technician.AverageRating*technician.ReviewCount;
        technician.ReviewCount += 1;
        technician.AverageRating = (oldTotal+ model.Rating)/technician.ReviewCount;
        await _context.SaveChangesAsync();
        TempData["Message"] = "Thank you! Your review has been saved.";
        return RedirectToAction("MyRequests");

    }

}

   

