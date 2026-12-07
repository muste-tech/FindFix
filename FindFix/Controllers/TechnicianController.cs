using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FindFix.Data;
using FindFix.Models;
using FindFix.Models.ViewModels;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using System.Data;
using FindFix.Services;


namespace FindFix.Controllers;
 [Authorize (Roles = "Technician")]
 public class TechnicianController : Controller
{
    private readonly AppDbContext _context ;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly  ImageServer _imageSaver;
    private readonly ILogger<TechnicianController> _logger;
    private readonly INotificationService _notifier;
    public TechnicianController (AppDbContext context, UserManager<ApplicationUser> userManager, ImageServer imageSaver,ILogger<TechnicianController> logger, INotificationService notifier )
    {
        _context = context;
        _userManager = userManager;
        _imageSaver = imageSaver;
        _logger= logger;
        _notifier = notifier;
    }
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians.AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId);
        if (technician == null)
        {
            return NotFound();
        }
        ViewBag.IsAvailable = technician.IsAvailable;
        ViewBag.IsVerified = technician.IsVerified;
        ViewBag.ProfileImageUrl = technician.ProfileImageUrl;
        return View();
    }
    [HttpGet]
    public async Task<IActionResult> CompleteProfile ( string? stateQuery)
    {
        var userId = _userManager.GetUserId(User);
        var user = await _userManager.GetUserAsync(User);
        var technician = await _context.Technicians
        .Include(t=> t.Services)
        .Include(t=> t.Qualifications)
        .FirstOrDefaultAsync(t=> t.UserId == userId);
        if (technician == null)
        {
            return NotFound();
        }
        var allServices = await _context.Services
        .OrderBy(s => s.Name)
        .ToListAsync();
        var model = new TechnicianProfileViewModel
        {
            Description = technician.Description,
            Location = technician.Location,
            YearsOfExperience = technician.YearsOfExperience,
            PhoneNumber = user?.PhoneNumber,
            ProfileImageUrl =technician.ProfileImageUrl,
            SelectedServiceIds = technician.Services.Select(s => s.Id).ToList(),
            AllServices = allServices.Select(s => new ServiceOptionViewModel
            {
                Id =s.Id,
                Name = s.Name,
                Category = s.Category
            }).ToList(),
            Qualifications = technician.Qualifications.Select(q=> new QualificationInputViewModel
            {
                Title = q.Title,
                Institution = q.Institution,
                Year  = q.Year,
                DocumentUrl = q.DocumentUrl
            }).ToList()

        };

        model.Qualifications.Add(new QualificationInputViewModel());
        model.Qualifications.Add(new QualificationInputViewModel());
        

        // FUTA-only: the area list no longer depends on a state choice
        ViewBag.Areas = await _context.LocationAreas
        .Where(a => a.isActive && a.Location.isActive)
        .OrderBy(a => a.Name)
        .Select(a => a.Name)
        .ToListAsync();
        ViewBag.States = await _context.Locations
        .Where(l => l.isActive)
        .OrderBy(l => l.Name)
        .Select(l => l.Name)
        .ToListAsync();
        ViewBag.SelectedState = ((List<string>?)ViewBag.States)?.FirstOrDefault();
         return View (model);
    }
  
   [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteProfile(TechnicianProfileViewModel model)
    {
         _logger.LogInformation("Profile POST: photo ={Hasphoto}, valid={Valid}",
          model.ProfilePhoto != null, ModelState.IsValid);
        var allServices = await _context.Services.ToListAsync();
        model.AllServices =allServices.Select(s=> new ServiceOptionViewModel
        {
            Id = s.Id,
            Name = s.Name,
            Category = s.Category
        }).ToList();
        if (!model.SelectedServiceIds.Any())
        {
            ModelState.AddModelError(nameof(model.SelectedServiceIds), "Please select at least one service");
        }
        for (int i = 0; i < model.Qualifications.Count; i++)
        {
           var q = model.Qualifications[i]; 
           if (string.IsNullOrWhiteSpace(q.Title)&& string.IsNullOrWhiteSpace(q.Institution) && q.Year == null)
           {
             ModelState.Remove($"Qulifications[{i}].Title");
             ModelState.Remove($"Qulifications[{i}].Institution");
             ModelState.Remove($"Qulifications[{i}].Year");


           }
        }
        if (!ModelState.IsValid)
        {
            await LoadLocationLists(model, null);
            return View(model);
        }

         // Keep the existing photo when the edit form is submitted without a new one
         model.ProfileImageUrl ??= await _context.Technicians
             .Where(t => t.UserId == _userManager.GetUserId(User))
             .Select(t => t.ProfileImageUrl)
             .FirstOrDefaultAsync();


         var UserId = _userManager.GetUserId(User);
         var technician = await _context.Technicians
         .Include (t => t.Services)
         .Include (t => t.Qualifications)
         .FirstOrDefaultAsync(t => t.UserId == UserId);

         if (technician == null)
         {
            return NotFound();
         }
         technician.Description = model.Description;
         technician.Location = model.Location;
         technician.YearsOfExperience = model.YearsOfExperience;
         technician.IsProfileComplete = true;

         technician.Qualifications.Clear();
         foreach (var q in model.Qualifications.Where(q => !string.IsNullOrWhiteSpace(q.Title)))
         {
            var documentPath = await _imageSaver.SaveDocumentAsync(q.Document, "certificates");
            technician.Qualifications.Add(new Qualification
            {
                Title= q.Title!.Trim(),
                Institution = q.Institution?.Trim(),
                Year = q.Year,
                DocumentUrl = documentPath ?? q.DocumentUrl ?? string.Empty
            });
         }
          technician.Services.Clear();
         var selectedServices = allServices.Where(s => model.SelectedServiceIds.Contains(s.Id));
         foreach (var service in selectedServices)
         {
            technician.Services.Add(service);
         }
        
           
           var user = await _userManager.GetUserAsync(User);
        if (user != null)
        {
            user.PhoneNumber = model.PhoneNumber?.Trim();
            await _userManager.UpdateAsync(user);
        }
        var profilepath = await _imageSaver.SaveAsync(model.ProfilePhoto, "profiles");
        if(profilepath != null)
        {
            technician.ProfileImageUrl = profilepath;  
        }
        
           await _context.SaveChangesAsync();
           TempData["Message"] ="Profile updated successfully.";
        return RedirectToAction ("Index");
    }
    [HttpGet]
    public async Task<IActionResult> Reviews()
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians.FirstOrDefaultAsync(t => t.UserId == userId);
        if (technician == null)
        {
            return NotFound();
        }
        var reviews = await _context.Reviews
            .Include(r => r.Customer).ThenInclude(c => c.User)
            .Include(r => r.JobRequest).ThenInclude(j => j.Service)
            .Where(r => r.TechnicianId == technician.Id)
            .OrderByDescending(r => r.DateCreated)
            .Select(r => new TechnicianReviewRow
            {
                ReviewId = r.Id,
                Rating = r.Rating,
                Comment = r.Comment,
                DateCreated = r.DateCreated,
                CustomerName = r.Customer.User.FullName,
                ServiceName = r.JobRequest.Service.Name,
                JobRequestId = r.JobRequestId
            })
            .ToListAsync();

        var model = new TechnicianReviewsViewModel
        {
            AverageRating = technician.AverageRating,
            ReviewCount = technician.ReviewCount,
            Reviews = reviews,
            FiveStars = reviews.Count(r => r.Rating == 5),
            FourStars = reviews.Count(r => r.Rating == 4),
            ThreeStars = reviews.Count(r => r.Rating == 3),
            TwoStars = reviews.Count(r => r.Rating == 2),
            OneStar = reviews.Count(r => r.Rating == 1)
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAvailability()
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians.FirstOrDefaultAsync(t => t.UserId == userId);
        if (technician == null)
        {
            return NotFound();
        }
        technician.IsAvailable = !technician.IsAvailable;
        await _context.SaveChangesAsync();
        TempData["Message"] = technician.IsAvailable
            ? "You are visible in search again."
            : "You are hidden from search until you turn availability back on.";
        return RedirectToAction("Index");
    }

    public async Task<IActionResult> Requests()
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians.FirstOrDefaultAsync(t=>t.UserId==userId);
        if(technician == null)
        {
            return NotFound();
        }
        var requests = await _context.JobRequests
        .Include(j=>j.Review)
        .Include(j=>j.Customer).ThenInclude(c=>c.User)
        .Include(j=>j.Service)
        .Where(j=>j.TechnicianId==technician.Id)
        .OrderByDescending(j=> j.DateCreated)
        .Select(j => new TechnicianJobRequestViewModel
        {
            Id =j.Id,
            CustomerName = j.Customer.User.FullName,
            ServiceName = j.Service.Name,
            Description = j.Description,
            Location = j.Location,
            Status = j.Status,
            DateCreated = j.DateCreated,
            FaultPhotoUrl = j.FaultPhotoUrl,
            CustomerPhotoUrl = j.Customer.ProfileImageUrl
        }).ToListAsync();
        return View(requests);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept (int Id)
    {
        return await UpdateStatus(Id, JobStatus.Accepted);
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Decline (int Id)
    {
        return await UpdateStatus(Id, JobStatus.Declined);
    }
     [HttpPost]
     [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartJob (int id)
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians.FirstOrDefaultAsync(t=>t.UserId==userId);
        if (technician == null)
        {
            return NotFound();
        }
      var jobRequest = await _context.JobRequests
      .FirstOrDefaultAsync(j=>j.Id == id && j.TechnicianId== technician.Id);
      if (jobRequest== null)
      {
        return NotFound();
      }
      if (jobRequest.Status == JobStatus.Accepted)
      {
        jobRequest.Status = JobStatus.InProgress;
        await _context.SaveChangesAsync();
        await _notifier.JobStatusChangedAsync(jobRequest, $"Job #{jobRequest.Id} started.");
      }
      return RedirectToAction("Requests");
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete (int id)
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians.FirstOrDefaultAsync(t=>t.UserId==userId);
        if (technician == null)
        {
            return NotFound();
        }
      var jobRequest = await _context.JobRequests
      .FirstOrDefaultAsync(j=>j.Id == id && j.TechnicianId== technician.Id);
      if (jobRequest== null)
      {
        return NotFound();
      }
      if (jobRequest.Status == JobStatus.InProgress)
      {
        jobRequest.Status = JobStatus.Completed;
        await _context.SaveChangesAsync();
        await _notifier.JobStatusChangedAsync(jobRequest, $"Job #{jobRequest.Id} completed.");
      }
      return RedirectToAction("Requests");
    }
   private async Task<IActionResult> UpdateStatus (int id, JobStatus newStatus)
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians.FirstOrDefaultAsync(j=>j.UserId==userId);
        if(technician==null)
        {
            return NotFound();
        }
        var JobRequest = await _context.JobRequests
        .FirstOrDefaultAsync(j=>j.Id==id && j.TechnicianId == technician.Id);
        if(JobRequest==null)
        {
            return NotFound();
        }
        if (JobRequest.Status==JobStatus.pending)
        {
            JobRequest.Status = newStatus;
            await _context.SaveChangesAsync();
            var verb = newStatus == JobStatus.Accepted ? "accepted" : "declined";
            await _notifier.JobStatusChangedAsync(JobRequest, $"Job #{JobRequest.Id} {verb}.");
        }
        return RedirectToAction("Requests");
    
    }
    private async Task LoadLocationLists(TechnicianProfileViewModel model, string? stateQuery)
    {
       // FUTA-only: one state, so every area is available
       ViewBag.States = await _context.Locations
       .Where(l=>l.isActive) 
       .OrderBy(l => l.Name)
       .Select(l=>l.Name)
       .ToListAsync();
       ViewBag.Areas = await _context.LocationAreas
       .Where(a => a.isActive && a.Location.isActive)
       .OrderBy(a => a.Name)
       .Select(a => a.Name)
       .ToListAsync();
       ViewBag.SelectedState = stateQuery ?? ((List<string>?)ViewBag.States)?.FirstOrDefault();
    }
}