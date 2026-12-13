using FindFix.Data;
using FindFix.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FindFix.Services;

/// <summary>
/// Makes sure every service in <see cref="ServiceCatalog"/> exists in the database.
/// Safe to run on every startup: it only adds what is missing and tidies up the
/// old hand-typed names ("carpentry", "Shoe Maker") into the catalogue spellings.
/// </summary>
public static class ServiceSeeder
{
    // Old names that should become the catalogue name.
    private static readonly Dictionary<string, string> LegacyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["carpentry"] = "Carpentry",
        ["Shoe Maker"] = "Shoe Maker & Cobbler",
        ["Electrician"] = "Electrical",
        ["Plumber"] = "Plumbing"
    };

    public static async Task ApplyAsync(AppDbContext context, ILogger logger)
    {
        // 1. Fold the old spellings into the catalogue names, keeping technician links.
        foreach (var (oldName, newName) in LegacyNames)
        {
            var oldRow = await context.Services
                .FirstOrDefaultAsync(s => s.Name == oldName);
            if (oldRow == null)
            {
                continue;
            }

            var newRow = await context.Services
                .FirstOrDefaultAsync(s => s.Name == newName);
            if (newRow == null)
            {
                // Nothing to merge into yet; just rename in place.
                oldRow.Name = newName;
                continue;
            }

            // MySQL matches names case-insensitively, so "carpentry" can resolve to the
            // already-correct "Carpentry" row. Never merge a row into itself.
            if (oldRow.Id == newRow.Id)
            {
                oldRow.Name = newName;
                continue;
            }

            // Re-point every technician from the old row to the new one.
            var linked = await context.Technicians
                .Include(t => t.Services)
                .Where(t => t.Services.Any(s => s.Id == oldRow.Id))
                .ToListAsync();

            foreach (var tech in linked)
            {
                tech.Services.Remove(oldRow);
                if (!tech.Services.Any(s => s.Id == newRow.Id))
                {
                    tech.Services.Add(newRow);
                }
            }

            var jobs = await context.JobRequests
                .Where(j => j.ServiceId == oldRow.Id)
                .ToListAsync();
            foreach (var job in jobs)
            {
                job.ServiceId = newRow.Id;
            }

            context.Services.Remove(oldRow);
            logger.LogInformation("Merged old service {Old} into {New}.", oldName, newName);
        }

        await context.SaveChangesAsync();

        // 2. Add anything from the catalogue that is missing, and refresh categories.
        var existing = await context.Services.ToDictionaryAsync(s => s.Name, StringComparer.OrdinalIgnoreCase);
        var added = 0;

        foreach (var (name, category) in ServiceCatalog.Entries)
        {
            if (existing.TryGetValue(name, out var row))
            {
                if (row.Category != category)
                {
                    row.Category = category;
                }
                continue;
            }

            context.Services.Add(new Service { Name = name, Category = category, IsActive = true });
            added++;
        }

        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (RatingService.IsUniqueViolation(ex))
        {
            // Another instance seeded the same rows at the same moment.
            logger.LogWarning("Service seeding raced another instance; the unique index kept the catalogue clean.");
            foreach (var entry in context.ChangeTracker.Entries<Service>().Where(e => e.State == EntityState.Added).ToList())
            {
                entry.State = EntityState.Detached;
            }
        }
        if (added > 0)
        {
            logger.LogInformation("Added {Count} services to the catalogue.", added);
        }
    }
}
