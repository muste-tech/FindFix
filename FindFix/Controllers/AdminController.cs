using FindFix.Data;
using FindFix.Models;
using FindFix.Models.ViewModels;
using FindFix.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FindFix.Controllers;
 [Authorize (Roles = "Admin")]
 public class AdminController : Controller
{
    private readonly AppDbContext _context;
    private readonly RatingService _ratingService;
    public AdminController(AppDbContext context, RatingService ratingService)
    {
        _context = context;
        _ratingService = ratingService;
    }

    /// <summary>Truncates (with a hard cap) is not acceptable for catalogue names — reject over-long input instead.</summary>
    private static string? LengthError(string value, int max, string what)
        => value.Length > max ? $"{what} must be {max} characters or fewer." : null;
    [HttpGet]
    public async Task <IActionResult> Index ()
    { 
        var technicians = await _context.Technicians
            .Include(t => t.User)
            .Include(t => t.Services)
            .Include(t => t.Qualifications)
            .AsNoTracking()
            .ToListAsync();

        var customers = await _context.Customers
            .Include(c => c.User)
            .AsNoTracking()
            .ToListAsync();

        // Count in the database and return one row per (person, status), rather
        // than pulling every job and review into memory. The result stays small
        // no matter how many jobs the app has handled.
        var technicianJobCounts = await _context.JobRequests
            .GroupBy(j => new { j.TechnicianId, j.Status })
            .Select(g => new { g.Key.TechnicianId, g.Key.Status, Count = g.Count() })
            .ToListAsync();

        var customerJobCounts = await _context.JobRequests
            .GroupBy(j => new { j.CustomerId, j.Status })
            .Select(g => new
            {
                g.Key.CustomerId,
                g.Key.Status,
                Count = g.Count(),
                Last = g.Max(j => j.DateCreated)
            })
            .ToListAsync();

        var reviewCounts = await _context.Reviews
            .GroupBy(r => r.CustomerId)
            .Select(g => new { CustomerId = g.Key, Count = g.Count() })
            .ToListAsync();

        var reportedReviews = await _context.Reviews
            .Where(r => r.IsReported)
            .OrderByDescending(r => r.ReportedAt)
            .Select(r => new ReportedReviewRow
            {
                ReviewId = r.Id,
                TechnicianName = r.Technician.User.FullName,
                CustomerName = r.Customer.User.FullName,
                Rating = r.Rating,
                Comment = r.Comment,
                ReportReason = r.ReportReason ?? "",
                ReportedAt = r.ReportedAt
            })
            .ToListAsync();

        var technicianCounts = technicianJobCounts
            .GroupBy(x => x.TechnicianId)
            .ToDictionary(
                g => g.Key,
                g => (
                    Completed: g.Where(x => x.Status == JobStatus.Completed).Sum(x => x.Count),
                    LostOrDeclined: g.Where(x =>
                            x.Status == JobStatus.Declined || x.Status == JobStatus.Cancelled)
                        .Sum(x => x.Count)));

        var customerCounts = customerJobCounts
            .GroupBy(x => x.CustomerId)
            .ToDictionary(
                g => g.Key,
                g => (
                    Sent: g.Sum(x => x.Count),
                    Completed: g.Where(x => x.Status == JobStatus.Completed).Sum(x => x.Count),
                    Last: g.Max(x => x.Last)));

        var outcomeCounts = reviewCounts.ToDictionary(x => x.CustomerId, x => x.Count);

        var model = new AdminDashboardViewModel
        {
            ReportedReviews = reportedReviews,
            Technicians = technicians
            .OrderBy(t => t.IsVerified)
            .ThenBy(t => t.User.FullName)
            .Select(t =>
            {
                var counts = technicianCounts.TryGetValue(t.Id, out var c)
                    ? c
                    : (Completed: 0, LostOrDeclined: 0);
                return new TechnicianRow
                {
                    Id = t.Id,
                    Name = t.User.FullName,
                    Email = t.User.Email ?? "",
                    Phone = t.User.PhoneNumber ?? "",
                    Services = string.Join(", ", t.Services.Select(s => s.Name)),
                    Location = t.Location ?? "",
                    AverageRating = t.AverageRating,
                    ReviewCount = t.ReviewCount,
                    JobsCompleted = counts.Completed,
                    JobsLostOrDeclined = counts.LostOrDeclined,
                    IsVerified = t.IsVerified,
                    IsProfileComplete = t.IsProfileComplete,
                    Joined = t.DateRegistered,
                    Qualifications = t.Qualifications
                        .OrderByDescending(q => q.Year)
                        .Select(q => new QualificationRow
                        {
                            Title = q.Title ?? "",
                            Institution = q.Institution ?? "",
                            Year = q.Year,
                            DocumentUrl = q.DocumentUrl
                        })
                        .ToList()
                };
            }).ToList(),
            Customers = customers
            .OrderBy(c => c.User.FullName)
            .Where(c => c.User.Email != AdminExclusions.SystemEmail)
            .Select(c =>
            {
                var counts = customerCounts.TryGetValue(c.Id, out var cj)
                    ? cj
                    : (Sent: 0, Completed: 0, Last: (DateTime?)null);
                return new CustomerRow
                {
                    Id = c.Id,
                    Name = c.User.FullName,
                    Email = c.User.Email ?? string.Empty,
                    Location = c.Location ?? "",
                    JobsSent = counts.Sent,
                    JobsCompleted = counts.Completed,
                    ReviewLeft = outcomeCounts.TryGetValue(c.Id, out var left) ? left : 0,
                    LastActivity = counts.Last,
                    DateRegistered = c.DateRegistered
                };
            }).ToList()
        };

        return View (model);
       
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DismissReviewReport(int id)
    {
        var review = await _context.Reviews.FirstOrDefaultAsync(r => r.Id == id && r.IsReported);
        if (review == null)
        {
            return NotFound();
        }

        review.IsReported = false;
        review.ReportReason = null;
        review.ReportedAt = null;
        await _ratingService.ExecuteInTransactionAsync(async () =>
        {
            await _context.SaveChangesAsync();
            await _ratingService.RecomputeAsync(review.TechnicianId);
            await _context.SaveChangesAsync();
        });

        TempData["Message"] = "Report dismissed.";
        return RedirectToAction("Index");
    }

    /// <summary>
    /// Removes an abusive review entirely (previously there was no way to act
    /// on a report except dismissing it). The technician's rating is recomputed
    /// from what remains.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteReview(int id)
    {
        var review = await _context.Reviews.FirstOrDefaultAsync(r => r.Id == id);
        if (review == null)
        {
            return NotFound();
        }

        var technicianId = review.TechnicianId;
        await _ratingService.ExecuteInTransactionAsync(async () =>
        {
            _context.Reviews.Remove(review);
            await _context.SaveChangesAsync();
            await _ratingService.RecomputeAsync(technicianId);
            await _context.SaveChangesAsync();
        });

        TempData["Message"] = "Review removed.";
        return RedirectToAction("Index");
    }

    [HttpGet]
    public async Task<IActionResult> Services()
    {
        var services = await _context.Services
            .Include(s => s.Technicians)
            .OrderBy(s => s.Category)
            .ThenBy(s => s.Name)
            .ToListAsync();
        return View(services);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddService(string name, string category)
    {
        name = (name ?? string.Empty).Trim();
        category = string.IsNullOrWhiteSpace(category) ? "Other" : category.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Message"] = "Enter a service name.";
            return RedirectToAction("Services");
        }
        if (LengthError(name, 120, "Service name") is { } nameErr)
        {
            TempData["Message"] = nameErr;
            return RedirectToAction("Services");
        }
        if (LengthError(category, 80, "Category") is { } catErr)
        {
            TempData["Message"] = catErr;
            return RedirectToAction("Services");
        }
        if (await _context.Services.AnyAsync(s => s.Name == name))
        {
            TempData["Message"] = $"{name} already exists.";
            return RedirectToAction("Services");
        }

        _context.Services.Add(new Service { Name = name, Category = category });
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (RatingService.IsUniqueViolation(ex))
        {
            TempData["Message"] = $"{name} already exists.";
            return RedirectToAction("Services");
        }
        TempData["Message"] = $"{name} added to {category}.";
        return RedirectToAction("Services");
    }

    [HttpGet]
    public async Task<IActionResult> Locations()    {
        var locations = await _context.Locations
            .Include(l => l.Areas)
            .OrderBy(l => l.Name)
            .ToListAsync();
        return View(locations);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddLocation(string name)
    {
        name = (name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Message"] = "Enter a state name.";
            return RedirectToAction("Locations");
        }
        if (LengthError(name, 120, "State name") is { } err)
        {
            TempData["Message"] = err;
            return RedirectToAction("Locations");
        }
        if (await _context.Locations.AnyAsync(l => l.Name == name))
        {
            TempData["Message"] = $"{name} already exists.";
            return RedirectToAction("Locations");
        }
        _context.Locations.Add(new Location { Name = name, isActive = true });
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (RatingService.IsUniqueViolation(ex))
        {
            TempData["Message"] = $"{name} already exists.";
            return RedirectToAction("Locations");
        }
        TempData["Message"] = $"{name} added.";
        return RedirectToAction("Locations");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddArea(int locationId, string name)
    {
        name = (name ?? string.Empty).Trim();
        var location = await _context.Locations.FirstOrDefaultAsync(l => l.Id == locationId);
        if (location == null)
        {
            return NotFound();
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Message"] = "Enter an area name.";
            return RedirectToAction("Locations");
        }
        if (LengthError(name, 160, "Area name") is { } err)
        {
            TempData["Message"] = err;
            return RedirectToAction("Locations");
        }
        if (await _context.LocationAreas.AnyAsync(a => a.LocationId == locationId && a.Name == name))
        {
            TempData["Message"] = $"{name} already exists in {location.Name}.";
            return RedirectToAction("Locations");
        }
        _context.LocationAreas.Add(new LocationArea { Name = name, LocationId = locationId, isActive = true });
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (RatingService.IsUniqueViolation(ex))
        {
            TempData["Message"] = $"{name} already exists in {location.Name}.";
            return RedirectToAction("Locations");
        }
        TempData["Message"] = $"{name} added to {location.Name}.";
        return RedirectToAction("Locations");
    }

    /// <summary>
    /// Renames a service (and moves it between categories). Jobs keep pointing at
    /// the same row, so old requests keep working with the corrected wording.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditService(int id, string name, string? category)
    {
        name = (name ?? string.Empty).Trim();
        category = (category ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Message"] = "A service needs a name.";
            return RedirectToAction("Services");
        }
        if (LengthError(name, 120, "Service name") is { } nameErr)
        {
            TempData["Message"] = nameErr;
            return RedirectToAction("Services");
        }
        if (LengthError(category, 80, "Category") is { } catErr)
        {
            TempData["Message"] = catErr;
            return RedirectToAction("Services");
        }

        var service = await _context.Services.FirstOrDefaultAsync(s => s.Id == id);
        if (service == null)
        {
            return NotFound();
        }

        var clash = await _context.Services
            .AnyAsync(s => s.Id != id && s.Name == name);
        if (clash)
        {
            TempData["Message"] = $"{name} already exists.";
            return RedirectToAction("Services");
        }

        service.Name = name;
        service.Category = category;
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (RatingService.IsUniqueViolation(ex))
        {
            TempData["Message"] = $"{name} already exists.";
            return RedirectToAction("Services");
        }
        TempData["Message"] = $"{name} updated.";
        return RedirectToAction("Services");
    }

    /// <summary>
    /// Hides a service from the catalogue without deleting it, so finished jobs
    /// and technician profiles that mention it still make sense.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleService(int id)
    {
        var service = await _context.Services.FirstOrDefaultAsync(s => s.Id == id);
        if (service == null)
        {
            return NotFound();
        }

        service.IsActive = !service.IsActive;
        await _context.SaveChangesAsync();
        TempData["Message"] = service.IsActive
            ? $"{service.Name} is back in the catalogue."
            : $"{service.Name} is hidden. Existing jobs are unaffected.";
        return RedirectToAction("Services");
    }

    /// <summary>Fixes a typo in an area name. Technicians keep their own free-text area.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditArea(int id, string name)
    {
        name = (name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Message"] = "An area needs a name.";
            return RedirectToAction("Locations");
        }
        if (LengthError(name, 160, "Area name") is { } err)
        {
            TempData["Message"] = err;
            return RedirectToAction("Locations");
        }

        var area = await _context.LocationAreas.FirstOrDefaultAsync(a => a.Id == id);
        if (area == null)
        {
            return NotFound();
        }

        var clash = await _context.LocationAreas
            .AnyAsync(a => a.Id != id && a.LocationId == area.LocationId && a.Name == name);
        if (clash)
        {
            TempData["Message"] = $"{name} already exists here.";
            return RedirectToAction("Locations");
        }

        area.Name = name;
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (RatingService.IsUniqueViolation(ex))
        {
            TempData["Message"] = $"{name} already exists here.";
            return RedirectToAction("Locations");
        }
        TempData["Message"] = $"{name} updated.";
        return RedirectToAction("Locations");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLocation(int id)
    {
        var location = await _context.Locations.FirstOrDefaultAsync(l => l.Id == id);
        if (location == null)
        {
            return NotFound();
        }
        location.isActive = !location.isActive;
        await _context.SaveChangesAsync();
        TempData["Message"] = location.isActive
            ? $"{location.Name} is now visible in search."
            : $"{location.Name} is hidden from search.";
        return RedirectToAction("Locations");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleArea(int id)
    {
        var area = await _context.LocationAreas.FirstOrDefaultAsync(a => a.Id == id);
        if (area == null)
        {
            return NotFound();
        }
        area.isActive = !area.isActive;
        await _context.SaveChangesAsync();
        TempData["Message"] = area.isActive
            ? $"{area.Name} is now visible in search."
            : $"{area.Name} is hidden from search.";
        return RedirectToAction("Locations");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleVerification(int id)
    {
        var technician = await _context.Technicians.FirstOrDefaultAsync(t=> t.Id ==id);
        if (technician == null)
        {
            return NotFound();
        }
        technician.IsVerified = !technician.IsVerified;
        await _context.SaveChangesAsync();
        TempData["Message"]= technician.IsVerified
        ?"Technician verified." : "Technician verification removed.";
        return RedirectToAction("Index", "Admin");

    }   
}