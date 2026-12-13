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
/// The conversation attached to a single job. Only the customer and the
/// technician on that job can read or post to it - the check runs on every
/// action, so a guessed job number gets a 404 rather than someone else's thread.
/// </summary>
[Authorize(Roles = "Customer,Technician")]
public class JobMessagesController : Controller
{
    private const int MaxMessageLength = 2000;

    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly INotificationService _notifier;

    public JobMessagesController(
        AppDbContext context,
        UserManager<ApplicationUser> userManager,
        INotificationService notifier)
    {
        _context = context;
        _userManager = userManager;
        _notifier = notifier;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int id)
    {
        var userId = _userManager.GetUserId(User);
        var job = await LoadJobForViewerAsync(id, userId);
        if (job == null)
        {
            return NotFound();
        }

        // Opening the thread marks the other side's messages as read
        var incoming = job.Messages
            .Where(m => m.SenderUserId != userId && !m.ReadByRecipient)
            .ToList();
        if (incoming.Count > 0)
        {
            incoming.ForEach(m => m.ReadByRecipient = true);
            await _context.SaveChangesAsync();
        }

        var model = new JobMessagesViewModel
        {
            JobId = job.Id,
            CustomerName = job.Customer.User.FullName,
            CustomerPhotoUrl = job.Customer.ProfileImageUrl,
            TechnicianName = job.Technician.User.FullName,
            TechnicianPhotoUrl = job.Technician.ProfileImageUrl,
            ServiceName = job.Service.Name,
            Status = job.Status,
            DateCreated = job.DateCreated,
            Description = job.Description,
            Location = job.Location,
            ViewerIsTechnician = job.Technician.UserId == userId,
            Messages = job.Messages
                .OrderBy(m => m.DateSent)
                .Select(m => new JobMessageRow
                {
                    Id = m.Id,
                    SenderName = m.SenderName,
                    Body = m.Body,
                    DateSent = m.DateSent,
                    IsMine = m.SenderUserId == userId
                })
                .ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("Index")]
    public async Task<IActionResult> Send(int id, string? body)
    {
        var userId = _userManager.GetUserId(User);
        var job = await LoadJobForViewerAsync(id, userId);
        if (job == null)
        {
            return NotFound();
        }

        // Declined/Cancelled/Completed threads are read-only: posting there used
        // to keep firing notifications on a finished conversation.
        if (!JobRules.IsOpen(job.Status))
        {
            TempData["Message"] = "This job is closed, so new messages cannot be sent.";
            return RedirectToAction("Index", new { id });
        }

        var text = (body ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            TempData["Message"] = "Type a message first.";
            return RedirectToAction("Index", new { id });
        }
        if (text.Length > MaxMessageLength)
        {
            TempData["Message"] = $"Messages are limited to {MaxMessageLength} characters. Nothing was sent.";
            return RedirectToAction("Index", new { id });
        }

        var user = await _userManager.GetUserAsync(User);
        var message = new JobMessage
        {
            JobRequestId = job.Id,
            SenderUserId = userId!,
            SenderName = user?.FullName ?? "FindFix user",
            Body = text,
            DateSent = DateTime.UtcNow
        };
        _context.JobMessages.Add(message);
        await _context.SaveChangesAsync();

        try
        {
            await _notifier.JobMessageSentAsync(message, job);
        }
        catch (Exception)
        {
            // The message is saved; a notification failure must not look like a failed send.
        }

        return RedirectToAction("Index", new { id });
    }

    /// <summary>
    /// Loads the job with both parties and its messages, but only if the
    /// signed-in user is one of the two people on it.
    /// </summary>
    private async Task<JobRequest?> LoadJobForViewerAsync(int id, string? userId)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        var job = await _context.JobRequests
            .Include(j => j.Customer).ThenInclude(c => c.User)
            .Include(j => j.Technician).ThenInclude(t => t.User)
            .Include(j => j.Service)
            .Include(j => j.Messages)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (job == null)
        {
            return null;
        }

        // A job where both sides are the same account is not a real conversation.
        // Older data can contain one, so refuse it rather than let a user message
        // themselves and read it back as if it came from someone else.
        if (AccountRules.IsSameAccount(job.Customer.UserId, job.Technician.UserId))
        {
            return null;
        }

        var isCustomer = job.Customer.UserId == userId;
        var isTechnician = job.Technician.UserId == userId;
        return isCustomer || isTechnician ? job : null;
    }
}
