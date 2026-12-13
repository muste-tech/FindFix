using FindFix.Data;
using FindFix.Models;
using Microsoft.EntityFrameworkCore;

namespace FindFix.Services;

/// <summary>Outcome of a guarded job-status change.</summary>
public enum JobTransitionResult
{
    Success,
    /// <summary>Someone else changed the job first (or it has since moved on).</summary>
    Conflict,
    /// <summary>The job is no longer in a state that allows this change.</summary>
    InvalidState,
    Expired,
    Unavailable
}

/// <summary>
/// Centralises every job-status write so the optimistic-concurrency handling,
/// the transition rules and the notification ordering are the same everywhere.
/// Notifications are sent only after a successful save, and a notification
/// failure never turns a persisted change into an error page.
/// </summary>
public class JobService
{
    private readonly AppDbContext _context;
    private readonly INotificationService _notifier;
    private readonly ILogger<JobService> _logger;

    public JobService(AppDbContext context, INotificationService notifier, ILogger<JobService> logger)
    {
        _context = context;
        _notifier = notifier;
        _logger = logger;
    }

    /// <summary>
    /// Moves a tracked job to <paramref name="to"/> if the transition is legal.
    /// Returns <see cref="JobTransitionResult.Conflict"/> when another request
    /// changed the row first, instead of throwing a 500.
    /// </summary>
    public async Task<JobTransitionResult> TransitionAsync(
        JobRequest job, JobStatus to, string? note, string notificationMessage)
    {
        if (!JobRules.CanTransition(job.Status, to))
        {
            return JobTransitionResult.InvalidState;
        }

        if (JobRules.HasExpired(job.Status, job.DateCreated, DateTime.UtcNow))
        {
            job.Status = JobStatus.Cancelled;
            await SaveOrConflictAsync(job);
            return JobTransitionResult.Expired;
        }

        job.Status = to;
        if (to == JobStatus.Declined && !string.IsNullOrWhiteSpace(note))
        {
            job.DeclineReason = note.Trim();
        }
        if (to == JobStatus.Cancelled && !string.IsNullOrWhiteSpace(note))
        {
            job.CancellationNote = note.Trim();
        }

        if (!await SaveOrConflictAsync(job))
        {
            return JobTransitionResult.Conflict;
        }

        await NotifySafelyAsync(() => _notifier.JobStatusChangedAsync(job, notificationMessage));
        return JobTransitionResult.Success;
    }

    /// <summary>Saves, returning false (and detaching) when the row changed underneath us.</summary>
    public async Task<bool> SaveOrConflictAsync(JobRequest job)
    {
        try
        {
            await _context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.Entry(job).State = EntityState.Detached;
            return false;
        }
    }

    /// <summary>Sends a SignalR notification without ever failing the request that triggered it.</summary>
    public async Task NotifySafelyAsync(Func<Task> send)
    {
        try
        {
            await send();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Notification failed after the change was already saved.");
        }
    }
}
