using FindFix.Data;
using FindFix.Models;
using FindFix.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FindFix.Controllers;

[Authorize]
public class SettingsController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;

    public SettingsController(UserManager<ApplicationUser> userManager, AppDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return NotFound();
        }

        return View(new SettingsViewModel
        {
            NotificationsEnabled = user.NotificationsEnabled
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(SettingsViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return NotFound();
        }

        user.NotificationsEnabled = model.NotificationsEnabled;
        // UpdateAsync already persists via the user store — the extra
        // SaveChangesAsync used to double-write the same row.
        await _userManager.UpdateAsync(user);

        TempData["Message"] = user.NotificationsEnabled
            ? "Job notifications are on. You will hear about changes while the app is open."
            : "Job notifications are off. Job updates still show on your request pages.";

        return RedirectToAction("Index");
    }
}
