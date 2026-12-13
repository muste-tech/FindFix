using FindFix.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FindFix.Services;

/// <summary>
/// Keeps the denormalised technician rating honest by recomputing it from the
/// Reviews table, inside the same transaction as the review write. The old
/// read-modify-write (AverageRating * ReviewCount + new) lost updates under
/// concurrency and drifted permanently once it went wrong.
/// </summary>
public class RatingService
{
    private readonly AppDbContext _context;

    public RatingService(AppDbContext context) => _context = context;

    /// <summary>
    /// Recomputes AverageRating/ReviewCount for a technician from the Reviews
    /// table (excluding reported reviews, which are under admin review).
    /// Call inside the same transaction as the change that affected reviews.
    /// </summary>
    public async Task RecomputeAsync(int technicianId, CancellationToken ct = default)
    {
        var stats = await _context.Reviews
            .AsNoTracking()
            .Where(r => r.TechnicianId == technicianId && !r.IsReported)
            .GroupBy(r => r.TechnicianId)
            .Select(g => new { Count = g.Count(), Average = g.Average(r => (double)r.Rating) })
            .FirstOrDefaultAsync(ct);

        var technician = await _context.Technicians.FirstOrDefaultAsync(t => t.Id == technicianId, ct);
        if (technician == null)
        {
            return;
        }

        technician.ReviewCount = stats?.Count ?? 0;
        technician.AverageRating = stats?.Average ?? 0;
    }

    /// <summary>Runs <paramref name="work"/> in a transaction, reusing the ambient one if present.</summary>
    public async Task ExecuteInTransactionAsync(Func<Task> work)
    {
        if (_context.Database.CurrentTransaction != null)
        {
            await work();
            return;
        }

        await using var tx = await _context.Database.BeginTransactionAsync();
        await work();
        await tx.CommitAsync();
    }

    /// <summary>True when a save failed because the unique index beat us to it.</summary>
    public static bool IsUniqueViolation(DbUpdateException ex)
        => ex.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
           || ex.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true
           || ex.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase);
}
