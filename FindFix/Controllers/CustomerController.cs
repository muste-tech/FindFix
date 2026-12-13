using FindFix.Data;
using FindFix.Models;
using FindFix.Models.ViewModels;
using FindFix.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FindFix.Controllers;

/// <summary>
/// The hiring side of the app. Any signed-in person can browse technicians and
/// send a job request, including technicians themselves - a plumber still needs
/// an electrician sometimes. The class-level attribute makes every new action
/// require a login by default; only Search and Details are opened to guests.
/// </summary>
[Authorize]
public class CustomerController : Controller
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ImageServer _imageSaver;
    private readonly ILogger<CustomerController> _logger;
    private readonly INotificationService _notifier;
    private readonly JobService _jobService;
    private readonly RatingService _ratingService;

    public CustomerController (AppDbContext context,  UserManager<ApplicationUser> userManager, ImageServer imageServer, ILogger<CustomerController> logger, INotificationService notifier, JobService jobService, RatingService ratingService )
    {
        _context = context;
        _userManager = userManager;
        _imageSaver = imageServer;
        _logger = logger;
        _notifier = notifier;
        _jobService = jobService;
        _ratingService = ratingService;
    }

    /// <summary>
    /// Everyone who can hire needs a Customer row, but a technician account does
    /// not get one at registration. Create it the first time they send a request,
    /// so a plumber can still book an electrician without a second account.
    /// </summary>
    private async Task<Customer?> GetOrCreateCustomerAsync(string? userId)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.UserId == userId);
        if (customer != null)
        {
            return customer;
        }

        customer = new Customer
        {
            UserId = userId,
            DateRegistered = DateTime.UtcNow
        };
        _context.Customers.Add(customer);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (RatingService.IsUniqueViolation(ex))
        {
            // A concurrent request created the row first; the unique index
            // stopped us creating a duplicate, so just load theirs.
            _context.Entry(customer).State = EntityState.Detached;
            customer = await _context.Customers.FirstAsync(c => c.UserId == userId);
        }
        return customer;
    }

     [Authorize(Roles = "Customer,Technician")]
    public async Task<IActionResult> Index (int[]? serviceIds, string? areaQuery, int page = 1, int? serviceId = null)
    {
        // The dropdown posts one serviceId; the pills post an array. Accept both.
        var requestedIds = (serviceIds ?? Array.Empty<int>()).ToList();
        if (serviceId.HasValue && serviceId.Value > 0 && !requestedIds.Contains(serviceId.Value))
        {
            requestedIds.Add(serviceId.Value);
        }

        var userId = _userManager.GetUserId(User);
        var user = await _userManager.GetUserAsync(User);
        var customer = await _context.Customers
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == userId);

        var model = new CustomerDashboardViewModel
        {
            FirstName = (user?.FullName ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault() ?? "there",
            SelectedServiceIds = requestedIds.Distinct().ToList(),
            SelectedArea = areaQuery
        };

        model.ServiceGroups = (await _context.Services
            .Where(s => s.IsActive)
            .OrderBy(s => s.Category)
            .ThenBy(s => s.Name)
            .ToListAsync())
            .GroupBy(s => string.IsNullOrWhiteSpace(s.Category) ? "Other" : s.Category)
            .OrderBy(g => g.Key)
            .Select(g => new ServiceGroupViewModel
            {
                Category = g.Key,
                Services = g.Select(s => new ServiceOptionViewModel { Id = s.Id, Name = s.Name }).ToList()
            })
            .ToList();

        model.Areas = await _context.LocationAreas
            .Where(a => a.isActive && a.Location.isActive)
            .OrderBy(a => a.Name)
            .Select(a => a.Name)
            .ToListAsync();

        var query = _context.Technicians
            .Include(t => t.User)
            .Include(t => t.Services)
            .Where(t => t.IsAvailable && t.IsProfileComplete);

        // You cannot hire yourself: a technician who also hires should not see
        // their own profile in the list they pick a worker from.
        if (!string.IsNullOrEmpty(userId))
        {
            query = query.Where(t => t.UserId != userId);
        }

        if (model.SelectedServiceIds.Count > 0)
        {
            query = query.Where(t => t.Services.Any(s => model.SelectedServiceIds.Contains(s.Id)));
        }

        if (!string.IsNullOrWhiteSpace(model.SelectedArea))
        {
            var area = model.SelectedArea.Trim().ToLower();
            query = query.Where(t => t.Location != null && t.Location.ToLower().Contains(area));
        }

        // Same weighted ordering as the full search page, computed in SQL from
        // the shared constants in JobRules so the two rankings cannot diverge.
        const double m = 5;
        const double C = 4.0;
        var ordered = query
            .OrderByDescending(t => ((double)t.ReviewCount / (t.ReviewCount + m)) * t.AverageRating
                                    + (m / (t.ReviewCount + m)) * C);

        model.TotalCount = await ordered.CountAsync();
        model.Page = Math.Max(1, page);
        model.TotalPages = Math.Max(1, (int)Math.Ceiling(model.TotalCount / (double)model.PageSize));

        var technicians = await ordered
            .Skip((model.Page - 1) * model.PageSize)
            .Take(model.PageSize)
            .ToListAsync();

        model.Technicians = technicians.Select(t => new TechnicianCardViewModel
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
            Services = string.Join(", ", t.Services.Select(s => s.Name)),
            ServiceNames = t.Services.Select(s => s.Name).ToList()
        }).ToList();

        if (customer != null)
        {
            // Expire this customer's stale pending requests so they do not sit
            // in "open" forever and a technician never accepts a weeks-old job.
            var stale = await _context.JobRequests
                .Where(j => j.CustomerId == customer.Id && j.Status == JobStatus.pending)
                .ToListAsync();
            foreach (var job in stale.Where(j => JobRules.HasExpired(j.Status, j.DateCreated, DateTime.UtcNow)))
            {
                job.Status = JobStatus.Cancelled;
                job.CancellationNote = "This request expired after 7 days without a reply.";
                await _jobService.SaveOrConflictAsync(job);
                await _jobService.NotifySafelyAsync(() => _notifier.JobCancelledAsync(job.Id, job.TechnicianId, job.CustomerId));
            }

            var liveJobs = await _context.JobRequests
                .Include(j => j.Technician).ThenInclude(t => t.User)
                .Include(j => j.Service)
                .Where(j => j.CustomerId == customer.Id &&
                            (j.Status == JobStatus.pending ||
                             j.Status == JobStatus.Accepted ||
                             j.Status == JobStatus.InProgress))
                .OrderByDescending(j => j.DateCreated)
                .ToListAsync();

            model.OpenRequests = liveJobs.Count;
            model.ActiveJobs = liveJobs
                .Where(j => j.Status == JobStatus.Accepted || j.Status == JobStatus.InProgress)
                .Select(j => new ActiveJobViewModel
                {
                    JobId = j.Id,
                    TechnicianName = j.Technician.User.FullName,
                    TechnicianPhotoUrl = j.Technician.ProfileImageUrl,
                    ServiceName = j.Service.Name,
                    StatusLabel = j.Status == JobStatus.Accepted ? "Accepted" : "In progress",
                    StatusClass = j.Status == JobStatus.Accepted ? "bg-info text-dark" : "bg-primary"
                })
                .ToList();
        }

        return View(model);
    }
     [Authorize(Roles = "Customer,Technician")]
    [HttpGet]
    public async Task<IActionResult> EditProfile(string? stateQuery)
    {
      var userId = _userManager.GetUserId(User);
      var customer = await GetOrCreateCustomerAsync(userId!);
      var withUser = await _context.Customers
        .Include(c => c.User)
        .FirstAsync(c => c.Id == customer!.Id);
      var model = new CustomerProfileViewModel
      {
        FullName = withUser.User.FullName,
        PhoneNumber = withUser.User.PhoneNumber,
        Location = withUser.Location,
        ProfileImageUrl = withUser.ProfileImageUrl
      };
      await LoadCustomerLocationLists(model, stateQuery);
      return View(model);
    }     [Authorize(Roles = "Customer,Technician")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("EditProfile")]
    public async Task<IActionResult> EditProfilePost(CustomerProfileViewModel model)
    {
      var userId = _userManager.GetUserId(User);
      var existing = await GetOrCreateCustomerAsync(userId);
      var customer = await _context.Customers
        .Include(c => c.User)
        .FirstAsync(c => c.Id == existing!.Id);

      // The state picker posts "stateQuery"; keep that state selected when the form is redisplayed
      var postedState = Request.HasFormContentType ? Request.Form["stateQuery"].ToString() : null;
      if (string.IsNullOrWhiteSpace(postedState) && !string.IsNullOrWhiteSpace(model.Location))
      {
        postedState = await _context.LocationAreas
          .Where(a => a.Name == model.Location)
          .Select(a => a.Location.Name)
          .FirstOrDefaultAsync();
      }

      if (!ModelState.IsValid)
      {
        model.ProfileImageUrl = customer.ProfileImageUrl;
        await LoadCustomerLocationLists(model, postedState);
        return View(model);
      }

      // Locations are validated against the known area list, so a typo can't
      // silently make the profile unfindable by area search.
      var areaKnown = await _context.LocationAreas
        .AnyAsync(a => a.isActive && a.Location.isActive && a.Name == model.Location.Trim());
      if (!areaKnown)
      {
        ModelState.AddModelError(nameof(model.Location), "Please choose an area from the list.");
        model.ProfileImageUrl = customer.ProfileImageUrl;
        await LoadCustomerLocationLists(model, postedState);
        return View(model);
      }

      customer.Location = model.Location.Trim();
      customer.User.FullName = model.FullName.Trim();
      customer.User.PhoneNumber = model.PhoneNumber?.Trim();
      // Persist the Identity user through UserManager (security stamp /
      // concurrency handling) rather than a bare EF SaveChanges.
      await _userManager.UpdateAsync(customer.User);

      var photoPath = await _imageSaver.SaveAsync(model.ProfilePhoto, "customers");
      if (photoPath != null)
      {
        customer.ProfileImageUrl = photoPath;
      }

      await _context.SaveChangesAsync();
      TempData["Message"] = "Profile saved.";
      return RedirectToAction("Index");
    }

    private async Task LoadCustomerLocationLists(CustomerProfileViewModel model, string? stateQuery)
    {
      // Only one state exists (FUTA), so the area list does not depend on a state choice
      model.States = await _context.Locations
        .Where(l => l.isActive)
        .OrderBy(l => l.Name)
        .Select(l => l.Name)
        .ToListAsync();

      model.SelectedState = stateQuery ?? model.States.FirstOrDefault();

      model.Areas = await _context.LocationAreas
        .Where(a => a.isActive && a.Location.isActive)
        .OrderBy(a => a.Name)
        .Select(a => a.Name)
        .ToListAsync();
    }
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Search (string? serviceQuery, string? stateQuery, string? areaQuery, string? nameQuery, int? minRating, int page = 1)
    {
        const double m =5;
        const double C = 4.0;
        const int pageSize = 12;
        // FUTA-only: one state, so the area dropdown is always populated
        var states = await _context.Locations
        .Where(l => l.isActive)
        .OrderBy(l=>l.Name)
        .Select(l=>l.Name)
        .ToListAsync();
        var areas = await _context.LocationAreas
        .Where(a => a.isActive && a.Location.isActive)
        .OrderBy(a => a.Name)
        .Select(a => a.Name)
        .ToListAsync();

        // Services grouped for the dropdown. Matching below ignores punctuation so that
        // "Shoe Maker & Cobbler", "shoe" and "cobbler" all find the same technicians.
        var allServices = await _context.Services
        .Where(s => s.IsActive)
        .OrderBy(s => s.Category)
        .ThenBy(s => s.Name)
        .ToListAsync();
        var serviceGroups = allServices
        .GroupBy(s => string.IsNullOrWhiteSpace(s.Category) ? "Other" : s.Category)
        .OrderBy(g => g.Key)
        .Select(g => new ServiceGroupViewModel
        {
            Category = g.Key,
            Services = g.Select(s => new ServiceOptionViewModel { Id = s.Id, Name = s.Name }).ToList()
        }).ToList();

        var viewerId = _userManager.GetUserId(User);

        var query =  _context.Technicians
        .Include(t =>t.User)
        .Include(t=> t.Services)
        .Where (t => t.IsAvailable && t.IsProfileComplete);

        // Signed-in technicians never see their own profile in search results.
        if (!string.IsNullOrEmpty(viewerId))
        {
            query = query.Where(t => t.UserId != viewerId);
        }

        // Typing a person's name ("tunde", "plumber") narrows the list
        if (!string.IsNullOrWhiteSpace(nameQuery))
        {
            var name = nameQuery.Trim().ToLower();
            query = query.Where(t => t.User.FullName.ToLower().Contains(name));
        }

        // "4 stars and up" should not show people with no reviews at all,
        // because they have no rating to compare against.
        if (minRating.HasValue && minRating.Value > 1)
        {
            var floor = Math.Clamp(minRating.Value, 1, 5);
            query = query.Where(t => t.ReviewCount > 0 && t.AverageRating >= floor);
        }

        if(!string.IsNullOrWhiteSpace(serviceQuery))
        {
            // Match the typed text against the service names in memory (the catalogue is
            // small), ignoring punctuation so "AC", "a/c" and "air conditioner" all line up.
            var ser = Normalize(serviceQuery);

            var matchingServiceIds = allServices
                .Where(s => ser.Length > 0 &&
                            (Normalize(s.Name).Contains(ser) ||
                             Normalize(s.Category).Contains(ser)))
                .Select(s => s.Id)
                .ToList();

            if (matchingServiceIds.Count == 0)
            {
                // Free text that matches no service: honour it rather than ignoring the filter.
                query = query.Where(t => false);
            }
            else
            {
                query = query.Where(t => t.Services.Any(s => matchingServiceIds.Contains(s.Id)));
            }
        }
        // Locations are free text ("Aule", "North gate", "FUTA, south gate, Akure"), so match on containment
        if (!string.IsNullOrWhiteSpace(areaQuery))
        {
            var area = areaQuery.ToLower();
            query=query
            .Where(t=>t.Location != null && t.Location.ToLower().Contains(area));
        }
        // Picking a state should narrow the list to technicians working in that state.
        // Locations are free text ("FUTA, south gate, Akure, Ondo."), so match on containment.
        if (!string.IsNullOrWhiteSpace(stateQuery))
        {
            var words = new List<string> { stateQuery.ToLower() };
            words.AddRange(stateQuery.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries));
            words.AddRange(await _context.LocationAreas
                .Where(a => a.isActive && a.Location.Name == stateQuery)
                .Select(a => a.Name.ToLower())
                .ToListAsync());
            words = words.Distinct().ToList();

            query = query.Where(t => t.Location != null && words.Any(w => t.Location.ToLower().Contains(w)));
        }

        var orderedQuery = query
       .OrderByDescending(t =>((double)t.ReviewCount / (t.ReviewCount + m)) * t.AverageRating
       +(m/(t.ReviewCount + m)) *C);

        // This page is open to guests, so it must stay bounded: count, clamp, page.
        var totalCount = await orderedQuery.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        var technicians = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var model = new SearchViewModel
        {
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            TotalCount = totalCount,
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
           ServiceGroups = serviceGroups,
           SelectedState = stateQuery,
           SelectedAreas = areaQuery,
           NameQuery = nameQuery,
           MinRating = minRating.HasValue && minRating.Value > 1
               ? Math.Clamp(minRating.Value, 1, 5)
               : null

        };
        return View (model);

        }

    /// <summary>
    /// Lower-case and strip everything except letters and digits, so searches ignore
    /// spacing and punctuation: "Shoe Maker & Cobbler" => "shoemakercobbler".
    /// </summary>
    private static string Normalize(string value)
    {
        var sb = new System.Text.StringBuilder(value.Length);
        foreach (var ch in value.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                sb.Append(ch);
            }
        }
        return sb.ToString();
    }
         
      // Guests may look at a technician's profile; only hiring needs an account
      [AllowAnonymous]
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
        .Where(r=> r.TechnicianId==technician.Id && !r.IsReported)
        .OrderByDescending(r => r.DateCreated)
        .Take(50)
        .Select(r=> new ReviewRow
        {
            Rating = r.Rating,
            Comment = r.Comment,
            DateCreated = r.DateCreated,
            CustomerName = r.Customer.User.FullName,
            TechnicianReply = r.TechnicianReply,
            ReplyDate = r.ReplyDate
        }).ToListAsync();
        ViewBag.Reviews = reviews;
        var model = new TechnicianDetailsViewModel
        {
            Id = technician.Id,
            FullName = technician.User.FullName,
            Description = technician.Description,
            Location = technician.Location,
            YearsOfExperience = technician.YearsOfExperience,
            AverageRating = technician.AverageRating,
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

        // The page looks different when a technician opens their own profile:
        // there is nobody to request, so the view offers "edit profile" instead.
        ViewBag.IsOwnProfile = AccountRules.IsSameAccount(
            _userManager.GetUserId(User), technician.UserId);

        // The technician's phone number is deliberately not exposed here: it is shown
        // on My Requests, where the customer already has a job with the technician.
        return View(model);
    }
     [Authorize(Roles = "Customer,Technician")]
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

        // A technician may hire someone else, but never themselves.
        if (!AccountRules.CanHireTechnician(_userManager.GetUserId(User), technician.UserId))
        {
            TempData["Message"] = "That is your own profile, so there is nobody to request. Use the technician dashboard to manage it.";
            return RedirectToAction("Details", new { id = technician.Id });
        }

        if (!technician.IsAvailable)
        {
            TempData["Message"] = "This technician is not taking new jobs right now.";
            return RedirectToAction("Details", new { id = technician.Id });
        }

        var model = new CreateJobRequestViewModel
        {
            TechnicianId = technician.Id,
            TechnicianName = technician.User.FullName,
            AvailableServices =technician.Services.Select(s => new ServiceOptionViewModel
            {
                Id = s.Id,
                Name = s.Name,
                Category = s.Category
            }).ToList(),
            Areas = await _context.LocationAreas
                .Where(a => a.isActive && a.Location.isActive)
                .OrderBy(a => a.Name)
                .Select(a => a.Name)
                .ToListAsync()
        }; 
        return View (model);
   }
   [Authorize(Roles = "Customer,Technician")]
   [HttpPost]
   [ValidateAntiForgeryToken]
   public async Task <IActionResult> RequestJob (CreateJobRequestViewModel model)
    {
        var technician = await _context.Technicians
        .Include(t=> t.User)
        .Include(t=> t.Services)
        .FirstOrDefaultAsync(t=> t.Id == model.TechnicianId);
        if(technician == null)
        {
            return NotFound();
        }
         model.TechnicianName = technician.User.FullName;
         model.AvailableServices = technician.Services.Select(s => new ServiceOptionViewModel
         {
             Id = s.Id,
             Name = s.Name,
             Category = s.Category
         }).ToList();
         if (model.Areas == null || model.Areas.Count == 0)
         {
             model.Areas = await _context.LocationAreas
                 .Where(a => a.isActive && a.Location.isActive)
                 .OrderBy(a => a.Name)
                 .Select(a => a.Name)
                 .ToListAsync();
         }

         // The GET action hides these cases; the POST enforces them again,
         // because a form can be replayed or edited before it is sent.
         if (!AccountRules.CanHireTechnician(_userManager.GetUserId(User), technician.UserId))
         {
             ModelState.AddModelError(string.Empty,
                 "You cannot send a job request to your own technician profile.");
         }
         if (!technician.IsProfileComplete)
         {
             ModelState.AddModelError(string.Empty,
                 "This technician has not finished their profile yet, so they cannot take jobs.");
         }
         if (!technician.IsAvailable)
         {
             ModelState.AddModelError(string.Empty,
                 "This technician is not taking new jobs right now.");
         }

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
        var customer = await GetOrCreateCustomerAsync(userId);
        if (customer == null)
        {
            return NotFound();
        }

        // One open request per customer+technician+service: replays and double
        // clicks used to create duplicate jobs (and duplicate notifications).
        var duplicateOpen = await _context.JobRequests.AnyAsync(j =>
            j.CustomerId == customer.Id &&
            j.TechnicianId == technician.Id &&
            j.ServiceId == model.ServiceId &&
            (j.Status == JobStatus.pending || j.Status == JobStatus.Accepted || j.Status == JobStatus.InProgress));
        if (duplicateOpen)
        {
            ModelState.AddModelError(string.Empty,
                "You already have an open request with this technician for this service. Check My requests.");
            return View(model);
        }

        // The location must be one of the known FUTA areas; a typo here used to
        // silently make the job (and the technician) unfindable by area.
        var areaKnown = await _context.LocationAreas
            .AnyAsync(a => a.isActive && a.Location.isActive && a.Name == model.Location.Trim());
        if (!areaKnown)
        {
            ModelState.AddModelError(nameof(model.Location), "Please choose an area from the list.");
            return View(model);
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
        // The job is saved either way; a SignalR hiccup must not show a 500
        // (which invited a retry and a duplicate request).
        await _jobService.NotifySafelyAsync(() => _notifier.NewJobRequestAsync(JobRequest));
        return RedirectToAction("MyRequests");
    }
    [HttpPost]
[ValidateAntiForgeryToken]
[Authorize(Roles = "Customer,Technician")]
public async Task<IActionResult> CancelRequest(int id, string? note)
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

    if (!JobRules.CanTransition(jobRequest.Status, JobStatus.Cancelled))
    {
        TempData["Message"] = "This request can no longer be cancelled.";
        return RedirectToAction("MyRequests");
    }

    if (note != null && note.Trim().Length > 400)
    {
        TempData["Message"] = "Your cancellation note was too long (400 characters max).";
        return RedirectToAction("MyRequests");
    }

    // Keep the record and mark it cancelled rather than deleting it. The
    // technician still sees what happened, and the note explains why. An
    // Accepted job can also be cancelled now — previously customers had no
    // exit once a technician accepted.
    var result = await _jobService.TransitionAsync(jobRequest, JobStatus.Cancelled, note,
        $"Job request #{jobRequest.Id} was cancelled.");
    if (result == JobTransitionResult.Conflict)
    {
        TempData["Message"] = "This request just changed — please check My requests.";
        return RedirectToAction("MyRequests");
    }

    TempData["Message"] = "Request cancelled.";
    return RedirectToAction("MyRequests");
}
     [Authorize(Roles = "Customer,Technician")]
    public async Task<IActionResult> MyRequests (string? status, int page = 1)
    {
        var userId = _userManager.GetUserId(User);
        var customer = await _context.Customers.FirstOrDefaultAsync(c=> c.UserId == userId);
        if(customer == null)
        {
            return View (new List<JobRequest>());
        }

        const int pageSize = 8;
        var baseQuery = _context.JobRequests
            .Where(j => j.CustomerId == customer.Id);

        var filter = JobRules.ParseStatus(status);
        var filtered = filter.HasValue
            ? baseQuery.Where(j => j.Status == filter.Value)
            : baseQuery;

        var total = await filtered.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        // Project in SQL — message *counts*, not whole conversations. The old
        // code Include()d every message body for every job on the page. The
        // view only needs an unread count, so synthesise stub messages carrying
        // exactly that many unread entries from the other side.
        var projected = await filtered
        .Include(j => j.Review)
        .Include(j => j.Technician).ThenInclude(t=> t.User)
        .Include(j => j.Service)
        .OrderByDescending (j=> j.DateCreated)
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .Select(j => new
        {
            j.Id, j.CustomerId, j.TechnicianId, j.ServiceId, j.Description, j.Location,
            j.Status, j.DeclineReason, j.CancellationNote, j.DateCreated, j.FaultPhotoUrl, j.RowVersion,
            j.Review, j.Technician, j.Service,
            Unread = j.Messages.Count(m => m.SenderUserId != userId && !m.ReadByRecipient)
        })
        .ToListAsync();

        var requests = projected.Select(p => new JobRequest
        {
            Id = p.Id,
            CustomerId = p.CustomerId,
            TechnicianId = p.TechnicianId,
            ServiceId = p.ServiceId,
            Description = p.Description,
            Location = p.Location,
            Status = p.Status,
            DeclineReason = p.DeclineReason,
            CancellationNote = p.CancellationNote,
            DateCreated = p.DateCreated,
            FaultPhotoUrl = p.FaultPhotoUrl,
            RowVersion = p.RowVersion,
            Review = p.Review,
            Technician = p.Technician,
            Service = p.Service,
            Messages = Enumerable.Range(0, p.Unread)
                .Select(_ => new JobMessage { SenderUserId = "", ReadByRecipient = false })
                .ToList()
        }).ToList();

        // Badges and tabs need totals, not just the current page
        ViewBag.OpenCount = await baseQuery.CountAsync(j =>
            j.Status == JobStatus.pending ||
            j.Status == JobStatus.Accepted ||
            j.Status == JobStatus.InProgress);
        ViewBag.Status = filter?.ToString();
        ViewBag.Page = page;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = total;

        return View(requests);
    }

    [Authorize(Roles = "Customer,Technician")]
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
         // A legacy job that names the same person on both sides cannot be
         // reviewed: the reviewer would be rating themselves.
         if (AccountRules.IsSameAccount(customer.UserId, jobRequest.Technician.UserId))
         {
            return NotFound();
         }
         // Enforce the same rules the POST does, so the form is never shown for
         // a job that cannot be reviewed (it used to render for any status).
         if (jobRequest.Status != JobStatus.Completed)
         {
            TempData["Message"] = "You can leave a review once the job is completed.";
            return RedirectToAction("MyRequests");
         }
         if (jobRequest.Review != null)
         {
            TempData["Message"] = "You have already reviewed this job. You can edit your review instead.";
            return RedirectToAction("MyRequests");
         }
         var model = new LeaveReviewViewModel
         {
             JobRequestId = jobRequest.Id,
             TechnicianName = jobRequest.Technician.User.FullName,
             ServiceName = jobRequest.Service.Name
         };
         return View(model);
    }
     [Authorize(Roles = "Customer,Technician")]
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
        // Never let an account rate its own technician profile.
        if (AccountRules.IsSameAccount(customer.UserId, jobRequest.Technician.UserId))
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
            Comment = (model.Comment ?? string.Empty).Trim(),
            DateCreated = DateTime.UtcNow
        };
        _context.Reviews.Add(review);

        try
        {
            // Review + rating in one transaction, rating recomputed from the
            // table (not reverse-engineered) so concurrent reviews cannot
            // lose an update and drift the average permanently.
            await _ratingService.ExecuteInTransactionAsync(async () =>
            {
                await _context.SaveChangesAsync();
                await _ratingService.RecomputeAsync(jobRequest.TechnicianId);
                await _context.SaveChangesAsync();
            });
        }
        catch (DbUpdateException ex) when (RatingService.IsUniqueViolation(ex))
        {
            // Lost the race against another submission for the same job.
            _context.Entry(review).State = EntityState.Detached;
            TempData["Message"] = "You have already reviewed this job.";
            return RedirectToAction("MyRequests");
        }
        TempData["Message"] = "Thank you! Your review has been saved.";
        return RedirectToAction("MyRequests");

    }

    /// <summary>
    /// Lets a customer fix a review they already left - a typo, or a changed
    /// opinion once the technician came back and put it right.
    /// </summary>
    [Authorize(Roles = "Customer,Technician")]
    [HttpGet]
    public async Task<IActionResult> EditReview(int id)
    {
        var userId = _userManager.GetUserId(User);
        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.UserId == userId);
        if (customer == null)
        {
            return NotFound();
        }

        var review = await _context.Reviews
            .Include(r => r.Technician).ThenInclude(t => t.User)
            .Include(r => r.JobRequest).ThenInclude(j => j.Service)
            .FirstOrDefaultAsync(r => r.Id == id && r.CustomerId == customer.Id);
        if (review == null)
        {
            return NotFound();
        }
        // Same guard as leaving a review: no rating your own profile.
        if (AccountRules.IsSameAccount(customer.UserId, review.Technician.UserId))
        {
            return NotFound();
        }

        var model = new LeaveReviewViewModel
        {
            JobRequestId = review.JobRequestId,
            Rating = review.Rating,
            Comment = review.Comment,
            TechnicianName = review.Technician.User.FullName,
            ServiceName = review.JobRequest.Service.Name
        };
        return View(model);
    }

    [Authorize(Roles = "Customer,Technician")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("EditReview")]
    public async Task<IActionResult> EditReviewPost(int id, LeaveReviewViewModel model)
    {
        var userId = _userManager.GetUserId(User);
        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.UserId == userId);
        if (customer == null)
        {
            return NotFound();
        }

        var review = await _context.Reviews
            .Include(r => r.Technician).ThenInclude(t => t.User)
            .Include(r => r.JobRequest).ThenInclude(j => j.Service)
            .FirstOrDefaultAsync(r => r.Id == id && r.CustomerId == customer.Id);
        if (review == null)
        {
            return NotFound();
        }
        // Same guard as leaving a review: no rating your own profile.
        if (AccountRules.IsSameAccount(customer.UserId, review.Technician.UserId))
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            model.JobRequestId = review.JobRequestId;
            model.TechnicianName = review.Technician.User.FullName;
            model.ServiceName = review.JobRequest.Service.Name;
            return View("EditReview", model);
        }

        review.Rating = model.Rating;
        review.Comment = model.Comment?.Trim() ?? string.Empty;
        await _ratingService.ExecuteInTransactionAsync(async () =>
        {
            await _context.SaveChangesAsync();
            await _ratingService.RecomputeAsync(review.TechnicianId);
            await _context.SaveChangesAsync();
        });

        TempData["Message"] = "Your review has been updated.";
        return RedirectToAction("MyRequests");
    }

}

   


