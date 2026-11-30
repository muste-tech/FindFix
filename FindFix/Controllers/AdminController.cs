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
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task <IActionResult> ToggleVerified(int id)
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
        return RedirectToAction ("Index");

    }   
}