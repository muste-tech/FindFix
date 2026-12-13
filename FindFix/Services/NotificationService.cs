using FindFix.Data;
using FindFix.Hubs;
using FindFix.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FindFix.Services;

/// <summary>
/// Sends job status updates to the two people involved in a job over SignalR,
/// skipping anyone who has turned notifications off in their settings.
/// </summary>
public interface INotificationService
{
    Task JobStatusChangedAsync(JobRequest job, string message);
    Task NewJobRequestAsync(JobRequest job);
    Task JobCancelledAsync(int jobId, int technicianId, int customerId);
    Task JobMessageSentAsync(JobMessage message, JobRequest job);
}

public class NotificationService : INotificationService
{
    private readonly AppDbContext _context;
    private readonly IHubContext<NotificationHub> _hub;

    public NotificationService(AppDbContext context, IHubContext<NotificationHub> hub)
    {
        _context = context;
        _hub = hub;
    }

    public async Task JobStatusChangedAsync(JobRequest job, string message)
    {
        var recipients = await RecipientsAsync(job.Id);
        if (recipients == null)
        {
            return;
        }

        await SendToAsync(
            new[] { recipients.Value.CustomerUserId, recipients.Value.TechnicianUserId },
            new
            {
                jobId = job.Id,
                status = job.Status.ToString(),
                message
            });
    }

    public async Task NewJobRequestAsync(JobRequest job)
    {
        var recipients = await RecipientsAsync(job.Id);
        if (recipients == null)
        {
            return;
        }

        // Only the technician needs to hear about a brand new request
        await SendToAsync(
            new[] { recipients.Value.TechnicianUserId },
            new
            {
                jobId = job.Id,
                status = job.Status.ToString(),
                message = $"New job request #{job.Id}."
            });
    }

    public async Task JobCancelledAsync(int jobId, int technicianId, int customerId)
    {
        var info = await _context.JobRequests
            .Where(j => j.Id == jobId)
            .Select(j => new { TechnicianUserId = j.Technician.UserId, j.CancellationNote })
            .FirstOrDefaultAsync();
        if (info == null)
        {
            return;
        }

        var message = $"Job request #{jobId} was cancelled.";
        if (!string.IsNullOrWhiteSpace(info.CancellationNote))
        {
            message += $" Reason: {info.CancellationNote}";
        }

        await SendToAsync(
            new[] { info.TechnicianUserId },
            new
            {
                jobId,
                status = JobStatus.Cancelled.ToString(),
                message
            });
    }

    public async Task JobMessageSentAsync(JobMessage message, JobRequest job)
    {
        var recipients = await RecipientsAsync(job.Id);
        if (recipients == null)
        {
            return;
        }

        // Only the other side of the conversation needs to hear about it
        var recipient = message.SenderUserId == recipients.Value.CustomerUserId
            ? recipients.Value.TechnicianUserId
            : recipients.Value.CustomerUserId;

        if (string.IsNullOrEmpty(recipient) || recipient == message.SenderUserId)
        {
            return;
        }

        await SendToAsync(
            new[] { recipient },
            new
            {
                jobId = job.Id,
                status = job.Status.ToString(),
                message = $"{message.SenderName}: {Truncate(message.Body, 90)}"
            });
    }

    private static string Truncate(string value, int max)
        => string.IsNullOrEmpty(value) || value.Length <= max
            ? value
            : value[..max] + "...";

    /// <summary>
    /// Sends only to users who still want notifications. Turning them off in
    /// settings therefore silences the push everywhere, on every device.
    /// </summary>
    private async Task SendToAsync(string[] userIds, object payload)
    {
        var wanted = await _context.Users
            .Where(u => userIds.Contains(u.Id) && u.NotificationsEnabled)
            .Select(u => u.Id)
            .ToListAsync();

        if (wanted.Count == 0)
        {
            return;
        }

        await _hub.Clients.Users(wanted).SendAsync("JobStatusChanged", payload);
    }

    private async Task<(string CustomerUserId, string TechnicianUserId)?> RecipientsAsync(int jobId)
    {
        var recipients = await _context.JobRequests
            .Where(j => j.Id == jobId)
            .Select(j => new
            {
                CustomerUserId = j.Customer.UserId,
                TechnicianUserId = j.Technician.UserId
            })
            .FirstOrDefaultAsync();

        return recipients == null
            ? null
            : (recipients.CustomerUserId, recipients.TechnicianUserId);
    }
}
