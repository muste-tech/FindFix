using System.Diagnostics;
using FindFix.Data;
using FindFix.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FindFix.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _context;

    public HomeController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        // The hero search offers the same FUTA areas as the full search page
        ViewBag.Areas = await _context.LocationAreas
            .Where(a => a.isActive && a.Location.isActive)
            .OrderBy(a => a.Name)
            .Select(a => a.Name)
            .ToListAsync();

        // ...and the same grouped service list, so the two search boxes match.
        ViewBag.ServiceGroups = await BuildServiceGroupsAsync();
        return View();
    }

    private async Task<List<ServiceGroupViewModel>> BuildServiceGroupsAsync()
    {
        var services = await _context.Services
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

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
