using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FindFix.Data;
using FindFix.Models;
using FindFix.Models.ViewModels;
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
    private readonly JobService _jobService;
    public TechnicianController (AppDbContext context, UserManager<ApplicationUser> userManager, ImageServer imageSaver,ILogger<TechnicianController> logger, INotificationService notifier, JobService jobService )
    {
        _context = context;
        _userManager = userManager;
        _imageSaver = imageSaver;
        _logger= logger;
        _notifier = notifier;
        _jobService = jobService;
    }
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        var user = await _userManager.GetUserAsync(User);
        var technician = await _context.Technicians.AsNoTracking()
            .FirstOrDefaultAsync(t => t.UserId == userId);
        if (technician == null)
        {
            return NotFound();
        }

        // Count in SQL; only the three latest rows of each kind are loaded.
        var pendingCount = await _context.JobRequests
            .CountAsync(j => j.TechnicianId == technician.Id && j.Status == JobStatus.pending);
        var activeCount = await _context.JobRequests
            .CountAsync(j => j.TechnicianId == technician.Id &&
                             (j.Status == JobStatus.Accepted || j.Status == JobStatus.InProgress));
        var completedCount = await _context.JobRequests
            .CountAsync(j => j.TechnicianId == technician.Id && j.Status == JobStatus.Completed);

        var pending = await _context.JobRequests
            .AsNoTracking()
            .Include(j => j.Customer).ThenInclude(c => c.User)
            .Include(j => j.Service)
            .Where(j => j.TechnicianId == technician.Id && j.Status == JobStatus.pending)
            .OrderByDescending(j => j.DateCreated)
            .Take(3)
            .ToListAsync();

        var active = await _context.JobRequests
            .AsNoTracking()
            .Include(j => j.Customer).ThenInclude(c => c.User)
            .Include(j => j.Service)
            .Where(j => j.TechnicianId == technician.Id &&
                        (j.Status == JobStatus.Accepted || j.Status == JobStatus.InProgress))
            .OrderByDescending(j => j.DateCreated)
            .Take(3)
            .ToListAsync();

        TechnicianJobRow Row (JobRequest j) => new()
        {
            Id = j.Id,
            CustomerName = j.Customer.User.FullName,
            CustomerPhotoUrl = j.Customer.ProfileImageUrl,
            ServiceName = j.Service.Name,
            Location = j.Location,
            DateCreated = j.DateCreated,
            Status = j.Status
        };

        // Same fair gate as the job actions: check the saved profile data,
        // not the possibly-stale flag, so the dashboard never offers Accept
        // to someone who would be turned away.
        var canWork = await _context.Technicians.AsNoTracking()
            .Include(t => t.Services).Include(t => t.User)
            .Where(t => t.UserId == userId)
            .Select(t => new { t.Description, t.Location, Phone = t.User.PhoneNumber, ActiveServices = t.Services.Count(s => s.IsActive) })
            .FirstOrDefaultAsync();
        var profileComplete = canWork is not null
            && !string.IsNullOrWhiteSpace(canWork.Description)
            && !string.IsNullOrWhiteSpace(canWork.Location)
            && !string.IsNullOrWhiteSpace(canWork.Phone)
            && canWork.ActiveServices > 0;

        var model = new TechnicianDashboardViewModel
        {
            FirstName = (user?.FullName ?? string.Empty)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? "there",
            ProfileImageUrl = technician.ProfileImageUrl,
            IsAvailable = technician.IsAvailable,
            IsVerified = technician.IsVerified,
            IsProfileComplete = profileComplete,
            AverageRating = technician.AverageRating,
            ReviewCount = technician.ReviewCount,
            Location = technician.Location,
            PendingCount = pendingCount,
            ActiveCount = activeCount,
            CompletedCount = completedCount,
            LatestRequests = pending.Select(Row).ToList(),
            LatestActive = active.Select(Row).ToList(),
            Menu = SectionMenu.ForTechnician("Index", pendingCount)
        };

        ViewBag.IsAvailable = technician.IsAvailable;
        ViewBag.IsVerified = technician.IsVerified;
        ViewBag.ProfileImageUrl = technician.ProfileImageUrl;
        return View(model);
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
        // Keep any service this technician already offers selectable even if it
        // has since been retired, so saving the profile does not silently drop it.
        var chosenIds = technician.Services.Select(s => s.Id).ToList();
        var allServices = await _context.Services
        .Where(s => s.IsActive || chosenIds.Contains(s.Id))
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
        // Only offer live services, plus anything already ticked on the form so a
        // validation round-trip does not lose the technician's selection.
        var posted = model.SelectedServiceIds ?? new List<int>();
        var allServices = await _context.Services
            .Where(s => s.IsActive || posted.Contains(s.Id))
            .ToListAsync();
        model.AllServices =allServices.Select(s=> new ServiceOptionViewModel
        {
            Id = s.Id,
            Name = s.Name,
            Category = s.Category
        }).ToList();
        if (model.SelectedServiceIds == null || !model.SelectedServiceIds.Any())
        {
            ModelState.AddModelError(nameof(model.SelectedServiceIds), "Please select at least one service");
        }
        for (int i = 0; i < model.Qualifications.Count; i++)
        {
           var q = model.Qualifications[i]; 
           if (string.IsNullOrWhiteSpace(q.Title)&& string.IsNullOrWhiteSpace(q.Institution) && q.Year == null)
           {
             ModelState.Remove($"Qualifications[{i}].Title");
             ModelState.Remove($"Qualifications[{i}].Institution");
             ModelState.Remove($"Qualifications[{i}].Year");


           }
        }
        // Location must be a known area — free-text typos made technicians
        // unfindable by area search.
        if (!string.IsNullOrWhiteSpace(model.Location))
        {
            var areaKnown = await _context.LocationAreas
                .AnyAsync(a => a.isActive && a.Location.isActive && a.Name == model.Location.Trim());
            if (!areaKnown)
            {
                ModelState.AddModelError(nameof(model.Location), "Please choose an area from the list.");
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
         // Rows with a document but no title used to vanish silently along with
         // the uploaded file. Keep them (title-less rows are filtered in the view);
         // the document isn't discarded without telling the user.
         foreach (var q in model.Qualifications.Where(q => !string.IsNullOrWhiteSpace(q.Title) || q.Document != null))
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
         // Only live services may be (re)added. A tampered form used to re-attach
         // admin-retired services; ones already on the profile stay via Clear/Add
         // only when still active — retired ones are dropped here, deliberately.
         var selectedServices = allServices.Where(s => s.IsActive && (model.SelectedServiceIds?.Contains(s.Id) ?? false));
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
            .Take(100)
            .Select(r => new TechnicianReviewRow
            {
                ReviewId = r.Id,
                Rating = r.Rating,
                Comment = r.Comment,
                DateCreated = r.DateCreated,
                CustomerName = r.Customer.User.FullName,
                ServiceName = r.JobRequest.Service.Name,
                JobRequestId = r.JobRequestId,
                TechnicianReply = r.TechnicianReply,
                ReplyDate = r.ReplyDate,
                IsReported = r.IsReported,
                ReportReason = r.ReportReason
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

    public async Task<IActionResult> Requests(string? status, int page = 1)
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians.FirstOrDefaultAsync(t=>t.UserId==userId);
        if(technician == null)
        {
            return NotFound();
        }

        const int pageSize = 8;
        var baseQuery = _context.JobRequests
            .Where(j => j.TechnicianId == technician.Id);

        var filter = JobRules.ParseStatus(status);
        var filtered = filter.HasValue
            ? baseQuery.Where(j => j.Status == filter.Value)
            : baseQuery;

        var total = await filtered.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        var requests = await filtered
        .Include(j=>j.Review)
        .Include(j=>j.Customer).ThenInclude(c=>c.User)
        .Include(j=>j.Service)
        .OrderByDescending(j=> j.DateCreated)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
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
            CustomerPhotoUrl = j.Customer.ProfileImageUrl,
            UnreadMessages = j.Messages.Count(m => m.SenderUserId != userId && !m.ReadByRecipient),
            MessageCount = j.Messages.Count,
            CancellationNote = j.CancellationNote
        }).ToListAsync();

        ViewBag.PendingCount = await baseQuery.CountAsync(j => j.Status == JobStatus.pending);

        var gate = await _context.Technicians.AsNoTracking()
            .Include(t => t.Services).Include(t => t.User)
            .FirstOrDefaultAsync(t => t.UserId == userId);
        ViewBag.CanWork = AccountRules.CanWork(gate);

        ViewBag.Status = filter?.ToString();
        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;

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
    public async Task<IActionResult> Decline (int Id, string? reason)
    {
        return await UpdateStatus(Id, JobStatus.Declined, reason);
    }
     [HttpPost]
     [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartJob (int id)
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians
            .Include(t => t.Services).Include(t => t.User)
            .FirstOrDefaultAsync(t=>t.UserId==userId);
        if (technician == null)
        {
            return NotFound();
        }
      var jobRequest = await _context.JobRequests
      .Include(j => j.Customer)
      .FirstOrDefaultAsync(j=>j.Id == id && j.TechnicianId== technician.Id);
      if (jobRequest== null)
      {
        return NotFound();
      }
      // A job can only exist between two different accounts.
      if (AccountRules.IsSameAccount(jobRequest.Customer.UserId, technician.UserId))
      {
        return NotFound();
      }
      // Fair gate: no technician may work a job on an incomplete profile.
      // The same check is applied to everyone; declining and messaging stay open.
      if (!AccountRules.CanWork(technician))
      {
          TempData["Message"] = ProfileIncompleteMessage(technician);
          return RedirectToAction("Requests");
      }
      if (jobRequest.Status == JobStatus.Accepted)
      {
        var result = await _jobService.TransitionAsync(jobRequest, JobStatus.InProgress, null,
            $"Job #{jobRequest.Id} started.");
        if (result == JobTransitionResult.Conflict)
        {
            TempData["Message"] = "That job just changed — please check your requests.";
        }
      }
      return RedirectToAction("Requests");
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete (int id)
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians
            .Include(t => t.Services).Include(t => t.User)
            .FirstOrDefaultAsync(t=>t.UserId==userId);
        if (technician == null)
        {
            return NotFound();
        }
      var jobRequest = await _context.JobRequests
      .Include(j => j.Customer)
      .FirstOrDefaultAsync(j=>j.Id == id && j.TechnicianId== technician.Id);
      if (jobRequest== null)
      {
        return NotFound();
      }
      // A job can only exist between two different accounts.
      if (AccountRules.IsSameAccount(jobRequest.Customer.UserId, technician.UserId))
      {
        return NotFound();
      }
      // Fair gate: no technician may work a job on an incomplete profile.
      // This only blocks moving work forward — the customer can still
      // cancel, and the technician can still decline, message, or finish
      // the profile and then complete the job.
      if (!AccountRules.CanWork(technician))
      {
          TempData["Message"] = ProfileIncompleteMessage(technician);
          return RedirectToAction("Requests");
      }
      if (jobRequest.Status == JobStatus.InProgress)
      {
        var result = await _jobService.TransitionAsync(jobRequest, JobStatus.Completed, null,
            $"Job #{jobRequest.Id} completed.");
        if (result == JobTransitionResult.Conflict)
        {
            TempData["Message"] = "That job just changed — please check your requests.";
        }
      }
      return RedirectToAction("Requests");
    }
   [HttpPost]
   [ValidateAntiForgeryToken]
   public async Task<IActionResult> ReplyToReview(int id, string? reply)
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians.FirstOrDefaultAsync(t => t.UserId == userId);
        if (technician == null)
        {
            return NotFound();
        }

        var review = await _context.Reviews
            .FirstOrDefaultAsync(r => r.Id == id && r.TechnicianId == technician.Id);
        if (review == null)
        {
            return NotFound();
        }

        var text = reply?.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            TempData["Message"] = "Write a reply first.";
            return RedirectToAction("Reviews");
        }
        if (text.Length > 600)
        {
            TempData["Message"] = "Your reply was too long (600 characters max). Nothing was saved.";
            return RedirectToAction("Reviews");
        }

        review.TechnicianReply = text;
        review.ReplyDate = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        TempData["Message"] = "Your reply is now visible to customers.";
        return RedirectToAction("Reviews");
    }

   [HttpPost]
   [ValidateAntiForgeryToken]
   public async Task<IActionResult> ReportReview(int id, string? reason)
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians.FirstOrDefaultAsync(t => t.UserId == userId);
        if (technician == null)
        {
            return NotFound();
        }

        var review = await _context.Reviews
            .FirstOrDefaultAsync(r => r.Id == id && r.TechnicianId == technician.Id);
        if (review == null)
        {
            return NotFound();
        }

        if (!review.IsReported)
        {
            var text = reason?.Trim();
            if (!string.IsNullOrWhiteSpace(text) && text.Length > 400)
            {
                TempData["Message"] = "Your report reason was too long (400 characters max). Nothing was saved.";
                return RedirectToAction("Reviews");
            }
            review.IsReported = true;
            review.ReportReason = string.IsNullOrWhiteSpace(text) ? "No reason given." : text;
            review.ReportedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            TempData["Message"] = "Reported. The FindFix team will review it.";
        }
        else
        {
            TempData["Message"] = "This review is already reported.";
        }

        return RedirectToAction("Reviews");
    }

   private async Task<IActionResult> UpdateStatus (int id, JobStatus newStatus, string? reason = null)
    {
        var userId = _userManager.GetUserId(User);
        var technician = await _context.Technicians
            .Include(t => t.Services).Include(t => t.User)
            .FirstOrDefaultAsync(j=>j.UserId==userId);
        if(technician==null)
        {
            return NotFound();
        }
        var JobRequest = await _context.JobRequests
        .Include(j => j.Customer)
        .FirstOrDefaultAsync(j=>j.Id==id && j.TechnicianId == technician.Id);
        if(JobRequest==null)
        {
            return NotFound();
        }
        // A job can only exist between two different accounts.
        if (AccountRules.IsSameAccount(JobRequest.Customer.UserId, technician.UserId))
        {
            return NotFound();
        }
        if (newStatus == JobStatus.Accepted && !technician.IsAvailable)
        {
            TempData["Message"] = "You are currently hidden from search. Turn availability on before accepting jobs.";
            return RedirectToAction("Requests");
        }
        // Fair gate: accepting work needs a complete profile (see
        // AccountRules.CanWork). Declining stays open, so an incomplete
        // technician can always say no, message the customer, or finish
        // the profile first — nobody is trapped or favoured.
        if (newStatus == JobStatus.Accepted && !AccountRules.CanWork(technician))
        {
            TempData["Message"] = ProfileIncompleteMessage(technician);
            return RedirectToAction("Requests");
        }

        if (JobRequest.Status == JobStatus.pending)
        {
            var note = reason?.Trim();
            if (!string.IsNullOrWhiteSpace(note) && note.Length > 400)
            {
                TempData["Message"] = "Your decline reason was too long (400 characters max).";
                return RedirectToAction("Requests");
            }

            var verb = newStatus == JobStatus.Accepted ? "accepted" : "declined";
            var message = $"Job #{JobRequest.Id} {verb}.";
            if (newStatus == JobStatus.Declined && !string.IsNullOrWhiteSpace(note))
            {
                message += $" Reason: {note}";
            }

            var result = await _jobService.TransitionAsync(JobRequest, newStatus, note, message);
            if (result == JobTransitionResult.Conflict)
            {
                TempData["Message"] = "That job just changed — please check your requests.";
            }
            else if (result == JobTransitionResult.Expired)
            {
                TempData["Message"] = "That request had already expired, so it was cancelled.";
            }
        }
        return RedirectToAction("Requests");
    
    }
    /// <summary>
    /// Friendly explanation of why work is blocked, naming exactly what is
    /// missing. Photo and qualifications are optional and never listed.
    /// </summary>
    private static string ProfileIncompleteMessage(Technician technician)
    {
        var missing = AccountRules.MissingProfileItems(technician);
        return $"Please complete your profile before accepting or working on jobs — still missing: {string.Join(", ", missing)}. "
             + "Open Complete profile, fill those in, then you can accept, start and complete work. "
             + "You can still decline jobs and message customers meanwhile.";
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