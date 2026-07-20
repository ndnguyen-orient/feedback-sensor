using AiEngineeringSensor.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace AiEngineeringSensor.Data;

/// <summary>
/// Day 4: the whole persistence layer for one table. Observation (from Core)
/// is used directly as the EF entity rather than introducing a parallel DTO -
/// fine at this scale, and it keeps Core dependency-free of EF Core since
/// only this project references the EF packages.
/// </summary>
public class ObservationDbContext : DbContext
{
    public ObservationDbContext(DbContextOptions<ObservationDbContext> options) : base(options)
    {
    }

    public DbSet<Observation> Observations => Set<Observation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Observation>(entity =>
        {
            entity.HasKey(o => o.Id);

            // Day 2's correlation lookup (repository + head SHA) and Day 4's
            // repeated-failure queries (repository + received-at) both filter
            // by repository, so index both access patterns.
            entity.HasIndex(o => new { o.Repository, o.HeadSha });
            entity.HasIndex(o => new { o.Repository, o.ReceivedAtUtc });
        });
    }
}
