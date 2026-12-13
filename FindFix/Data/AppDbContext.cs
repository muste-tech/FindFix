using FindFix.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
namespace FindFix.Data;
public class AppDbContext:IdentityDbContext <ApplicationUser>
{
    public AppDbContext (DbContextOptions <AppDbContext> options) : base(options)
    {
        
    }
    public DbSet<Technician> Technicians {get; set;}= null!;
    public DbSet<Customer> Customers {get; set;}= null!;
    public DbSet<Service> Services {get; set;}= null!;
    public DbSet<Qualification> Qualifications {get; set;}= null!;
    public DbSet<JobRequest> JobRequests {get; set;}= null!;
    public DbSet<JobMessage> JobMessages {get; set;} = null!;
    public DbSet<Review> Reviews {get; set;}= null!;
    public DbSet<Location> Locations {get; set;} = null!;
    public DbSet<LocationArea> LocationAreas {get; set;} = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Deleting a job removes its conversation with it
        builder.Entity<JobMessage>()
            .HasOne(m => m.JobRequest)
            .WithMany(j => j.Messages)
            .HasForeignKey(m => m.JobRequestId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<JobMessage>()
            .HasIndex(m => new { m.JobRequestId, m.DateSent });

        // One profile row per account. The unique index is what actually stops a
        // race from creating two Customer rows for the same user; lookups can
        // then rely on FirstOrDefault being unambiguous.
        builder.Entity<Customer>()
            .HasIndex(c => c.UserId)
            .IsUnique();
        builder.Entity<Technician>()
            .HasIndex(t => t.UserId)
            .IsUnique();

        // One review per job, enforced by the database rather than by a
        // check-then-insert in the controller.
        builder.Entity<Review>()
            .HasIndex(r => r.JobRequestId)
            .IsUnique();

        // Catalogue names are unique. MySQL's default collation is
        // case-insensitive, so "Plumbing" and "plumbing" still collide.
        builder.Entity<Service>()
            .HasIndex(s => s.Name)
            .IsUnique();
        builder.Entity<Location>()
            .HasIndex(l => l.Name)
            .IsUnique();
        builder.Entity<LocationArea>()
            .HasIndex(a => new { a.LocationId, a.Name })
            .IsUnique();

        // Hot paths: dashboards filter by person + status, search filters by
        // availability and completeness.
        builder.Entity<JobRequest>()
            .HasIndex(j => new { j.CustomerId, j.Status, j.DateCreated });
        builder.Entity<JobRequest>()
            .HasIndex(j => new { j.TechnicianId, j.Status, j.DateCreated });
        builder.Entity<Review>()
            .HasIndex(r => new { r.TechnicianId, r.DateCreated });
        builder.Entity<Technician>()
            .HasIndex(t => new { t.IsAvailable, t.IsProfileComplete });

        // A service is visible unless an admin hides it. The default keeps new rows
        // bookable even when they are inserted outside EF.
        builder.Entity<Service>()
            .Property(s => s.IsActive)
            .HasDefaultValue(true);

        // Reasonable column sizes instead of unbounded longtext everywhere.
        builder.Entity<Service>().Property(s => s.Name).HasMaxLength(120);
        builder.Entity<Service>().Property(s => s.Category).HasMaxLength(80);
        builder.Entity<Location>().Property(l => l.Name).HasMaxLength(120);
        builder.Entity<LocationArea>().Property(a => a.Name).HasMaxLength(160);
        builder.Entity<JobRequest>().Property(j => j.Location).HasMaxLength(255);
        builder.Entity<JobRequest>().Property(j => j.DeclineReason).HasMaxLength(400);
        builder.Entity<JobRequest>().Property(j => j.CancellationNote).HasMaxLength(400);
        builder.Entity<Technician>().Property(t => t.Location).HasMaxLength(255);
        builder.Entity<Customer>().Property(c => c.Location).HasMaxLength(255);
    }

}