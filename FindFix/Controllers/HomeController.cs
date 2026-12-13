using System.Diagnostics;
using FindFix.Data;
using FindFix.Models;
using FindFix.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FindFix.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public HomeController(AppDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        var model = new HomeViewModel
        {
            IsAuthenticated = User.Identity?.IsAuthenticated == true
        };

        // The hero search offers the same FUTA areas and grouped services
        // as the full search page, so the two boxes never drift apart.
        model.Areas = await _context.LocationAreas
            .Where(a => a.isActive && a.Location.isActive)
            .OrderBy(a => a.Name)
            .Select(a => a.Name)
            .ToListAsync();

        model.ServiceGroups = await BuildServiceGroupsAsync();

        if (!model.IsAuthenticated)
        {
            return View(model);
        }

        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return View(model);
        }

        model.FirstName = (user.FullName ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault() ?? "there";

        model.IsCustomer = User.IsInRole("Customer");
        model.IsTechnician = User.IsInRole("Technician");
        model.IsAdmin = User.IsInRole("Admin");

        if (model.IsCustomer)
        {
            var customerId = await _context.Customers
                .Where(c => c.UserId == user.Id)
                .Select(c => (int?)c.Id)
                .FirstOrDefaultAsync();

            if (customerId.HasValue)
            {
                model.OpenRequests = await _context.JobRequests
                    .CountAsync(j => j.CustomerId == customerId.Value &&
                                     (j.Status == JobStatus.pending ||
                                      j.Status == JobStatus.Accepted ||
                                      j.Status == JobStatus.InProgress));

                model.ActiveJobs = await _context.JobRequests
                    .CountAsync(j => j.CustomerId == customerId.Value &&
                                     (j.Status == JobStatus.Accepted ||
                                      j.Status == JobStatus.InProgress));
            }
        }

        if (model.IsTechnician)
        {
            var technician = await _context.Technicians
                .Where(t => t.UserId == user.Id)
                .Select(t => new
                {
                    t.Id,
                    t.IsProfileComplete,
                    t.IsAvailable,
                    t.AverageRating,
                    t.ReviewCount
                })
                .FirstOrDefaultAsync();

            if (technician != null)
            {
                model.ProfileComplete = technician.IsProfileComplete;
                model.IsAvailable = technician.IsAvailable;
                model.AverageRating = technician.AverageRating;
                model.ReviewCount = technician.ReviewCount;

                model.PendingJobs = await _context.JobRequests
                    .CountAsync(j => j.TechnicianId == technician.Id && j.Status == JobStatus.pending);

                model.ActiveJobs = await _context.JobRequests
                    .CountAsync(j => j.TechnicianId == technician.Id &&
                                     (j.Status == JobStatus.Accepted ||
                                      j.Status == JobStatus.InProgress));

                model.CompletedJobs = await _context.JobRequests
                    .CountAsync(j => j.TechnicianId == technician.Id && j.Status == JobStatus.Completed);
            }
        }

        if (model.IsAdmin)
        {
            model.PendingVerifications = await _context.Technicians
                .CountAsync(t => !t.IsVerified && t.IsProfileComplete);
        }

        return View(model);
    }

    private async Task<List<ServiceGroupViewModel>> BuildServiceGroupsAsync()
    {
        var services = await _context.Services
            .Where(s => s.IsActive)
            .OrderBy(s => s.Category)
            .ThenBy(s => s.Name)
            .ToListAsync();

        return services
            .GroupBy(s => string.IsNullOrWhiteSpace(s.Category) ? "Other" : s.Category)
            .OrderBy(g => g.Key)
            .Select(g => new ServiceGroupViewModel
            {
                Category = g.Key,
                Services = g.Select(s => new ServiceOptionViewModel { Id = s.Id, Name = s.Name }).ToList()
            })
            .ToList();
    }

    [AllowAnonymous]
    public IActionResult Privacy()
    {
        return View();
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    /// <summary>
    /// Shown for any URL that does not exist, instead of the browser's own
    /// "not found" screen. The original status code is kept by the middleware.
    /// </summary>
    [AllowAnonymous]
    public IActionResult NotFound(int? code)
    {
        ViewData["StatusCode"] = code ?? 404;
        return View();
    }
}
