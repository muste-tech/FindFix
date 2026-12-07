using System.Security.Cryptography.X509Certificates;
using FindFix.Data;
using FindFix.Models;
using FindFix.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace FindFix.Controllers;
 [Authorize (Roles = "Admin")]
 public class AdminController : Controller
{
    private readonly AppDbContext _context;
    public AdminController(AppDbContext context)
    {
        _context = context;
    }
    [HttpGet]
    public async Task <IActionResult> Index ()
    { 
        
        
              var  technicians = await _context.Technicians
        .Include(t=> t.User)
        .Include(t => t.Services)
        .ToListAsync();
          var customers = await _context.Customers
         .Include(c => c.User)
         .ToListAsync();
         var jobs = await _context.JobRequests
         .Select (j => new{j.CustomerId , j.TechnicianId, j.Status,  j.DateCreated})
         .ToListAsync();
           var reviews = await _context.Reviews
           .Select(r=>new {r.CustomerId})
           .ToListAsync();

           var model = new AdminDashboardViewModel
           {
               Technicians = technicians
               .OrderBy(t => t.IsVerified)
               .ThenBy(t=> t.User.FullName)
               .Select(t =>
               {
                   var techjobs = jobs.Where(j=> j.TechnicianId == t.Id);
                   return new TechnicianRow
                   {
                       Id = t.Id,
                       Name = t.User.FullName,
                       Email = t.User.Email ?? "",
                      Phone = t.User.PhoneNumber?? "",
                      Services = string.Join (", ", t.Services.Select(s=> s.Name)) ,
                      Location = t.Location ?? "",
                      AverageRating = t.AverageRating,
                      ReviewCount = t.ReviewCount,
                      JobsCompleted = techjobs.Count(j=> j.Status == JobStatus.Completed),
                      JobsLostOrDeclined = techjobs.Count(j =>
                      j.Status == JobStatus.Declined || j.Status == JobStatus.Cancelled),
                      IsVerified = t.IsVerified,
                      IsProfileComplete = t.IsProfileComplete,
                      Joined = t.DateRegistered
                   };
               }).ToList(),
               Customers = customers
               .OrderBy(c => c.User.FullName)
               .Where(c=>c.User.Email != "admin@findfix.test")
               .Select(c =>
               {
                   var custJobs = jobs.Where(j => j.CustomerId == c.Id).ToList();
                   return new CustomerRow
                   {
                       Id = c.Id,
                       Name = c.User.FullName,
                       Email = c. User.Email ?? string.Empty,
                       Location = c.Location ?? "",
                       JobsSent = custJobs.Count,
                       JobsCompleted = custJobs.Count (j => j.Status == JobStatus.Completed),
                       ReviewLeft = reviews.Count(r => r.CustomerId == c.Id),
                       LastActivity = custJobs.Any() ? custJobs.Max(j => j.DateCreated) : (DateTime?) null,
                       DateRegistered = c.DateRegistered



                   };
               }).ToList()
           };
        
           
         
         return View (model);
       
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
        if (await _context.Services.AnyAsync(s => s.Name == name))
        {
            TempData["Message"] = $"{name} already exists.";
            return RedirectToAction("Services");
        }

        _context.Services.Add(new Service { Name = name, Category = category });
        await _context.SaveChangesAsync();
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
        if (await _context.Locations.AnyAsync(l => l.Name == name))
        {
            TempData["Message"] = $"{name} already exists.";
            return RedirectToAction("Locations");
        }
        _context.Locations.Add(new Location { Name = name, isActive = true });
        await _context.SaveChangesAsync();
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
        if (await _context.LocationAreas.AnyAsync(a => a.LocationId == locationId && a.Name == name))
        {
            TempData["Message"] = $"{name} already exists in {location.Name}.";
            return RedirectToAction("Locations");
        }
        _context.LocationAreas.Add(new LocationArea { Name = name, LocationId = locationId, isActive = true });
        await _context.SaveChangesAsync();
        TempData["Message"] = $"{name} added to {location.Name}.";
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