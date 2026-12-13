using FindFix.Models;

namespace FindFix.Services;

/// <summary>
/// The single definition of how a job moves between statuses. Controllers used
/// to re-implement the same "only from X" checks (and each had its own copy of
/// the status parser), so a rule changed in one place silently diverged in
/// another. Everyone now asks <see cref="CanTransition"/>.
/// </summary>
public static class JobRules
{
    /// <summary>How long a request may sit unanswered before it expires.</summary>
    public static readonly TimeSpan PendingExpiry = TimeSpan.FromDays(7);

    /// <summary>Statuses in which the job is still "alive" and messaging is allowed.</summary>
    public static bool IsOpen(JobStatus status)
        => status is JobStatus.pending or JobStatus.Accepted or JobStatus.InProgress;

    /// <summary>True when a pending request has waited past <see cref="PendingExpiry"/>.</summary>
    public static bool HasExpired(JobStatus status, DateTime dateCreated, DateTime utcNow)
        => status == JobStatus.pending && utcNow - dateCreated > PendingExpiry;

    /// <summary>
    /// Whether <paramref name="from"/> may move to <paramref name="to"/>.
    /// Declined, Completed and Cancelled are terminal.
    /// </summary>
    public static bool CanTransition(JobStatus from, JobStatus to)
        => (from, to) switch
        {
            (JobStatus.pending, JobStatus.Accepted) => true,
            (JobStatus.pending, JobStatus.Declined) => true,
            (JobStatus.pending, JobStatus.Cancelled) => true,
            (JobStatus.Accepted, JobStatus.InProgress) => true,
            (JobStatus.Accepted, JobStatus.Cancelled) => true,
            (JobStatus.InProgress, JobStatus.Completed) => true,
            (JobStatus.InProgress, JobStatus.Cancelled) => true,
            _ => false
        };

    /// <summary>Reads a status filter from the query string, ignoring junk values.</summary>
    public static JobStatus? ParseStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        return Enum.TryParse<JobStatus>(value, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : null;
    }

    /// <summary>
    /// Bayesian-weighted score used to rank technicians (..average with too few
    /// reviews is shrunk towards the platform mean C).
    /// </summary>
    public static double WeightedRating(double averageRating, int reviewCount)
    {
        const double m = 5;   // prior weight: reviews needed before the average counts fully
        const double C = 4.0; // prior mean
        return reviewCount <= 0
            ? C
            : ((double)reviewCount / (reviewCount + m)) * averageRating
              + (m / (reviewCount + m)) * C;
    }
}
