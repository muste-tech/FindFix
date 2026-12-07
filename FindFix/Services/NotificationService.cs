using FindFix.Data;
using FindFix.Hubs;
using FindFix.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace FindFix.Services;

/// <summary>
/// Sends job status updates to the two people involved in a job over SignalR.
/// </summary>
public interface INotificationService
{
    Task JobStatusChangedAsync(JobRequest job, string message);
    Task NewJobRequestAsync(JobRequest job);
    Task JobCancelledAsync(int jobId, int technicianId, int customerId);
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

        await _hub.Clients.Users(new[] { recipients.Value.CustomerUserId, recipients.Value.TechnicianUserId })
            .SendAsync("JobStatusChanged", new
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
        await _hub.Clients.User(recipients.Value.TechnicianUserId)
            .SendAsync("JobStatusChanged", new
            {
                jobId = job.Id,
                status = job.Status.ToString(),
                message = $"New job request #{job.Id}."
            });
    }

    public async Task JobCancelledAsync(int jobId, int technicianId, int customerId)
    {
        var technicianUserId = await _context.Technicians
            .Where(t => t.Id == technicianId)
            .Select(t => t.UserId)
            .FirstOrDefaultAsync();
        if (technicianUserId == null)
        {
            return;
        }

        await _hub.Clients.User(technicianUserId)
            .SendAsync("JobStatusChanged", new
            {
                jobId,
                status = JobStatus.Cancelled.ToString(),
                message = $"Job request #{jobId} was cancelled."
            });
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
