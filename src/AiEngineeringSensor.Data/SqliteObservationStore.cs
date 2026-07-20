using AiEngineeringSensor.Core.Models;
using AiEngineeringSensor.Core.Storage;
using Microsoft.EntityFrameworkCore;

namespace AiEngineeringSensor.Data;

/// <summary>
/// Day 4: durable replacement for InMemoryObservationStore. Uses
/// IDbContextFactory rather than an injected DbContext so this can stay
/// registered as a Singleton (matching IObservationStore's Day 1-3 lifetime,
/// and AgentOrchestrator's) without the thread-safety problems of sharing one
/// DbContext across concurrent requests - each method creates and disposes
/// its own short-lived context.
/// </summary>
public class SqliteObservationStore : IObservationStore
{
    private readonly IDbContextFactory<ObservationDbContext> _contextFactory;

    public SqliteObservationStore(IDbContextFactory<ObservationDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task AddAsync(Observation observation)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        context.Observations.Add(observation);
        await context.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<Observation>> GetRecentAsync(int count = 20)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        return await context.Observations
            .OrderByDescending(o => o.ReceivedAtUtc)
            .Take(count)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Observation>> GetByRepositoryAsync(string repository)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        return await context.Observations
            .Where(o => o.Repository == repository)
            .OrderByDescending(o => o.ReceivedAtUtc)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<Observation?> FindByRepositoryAndShaAsync(string repository, string headSha)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        return await context.Observations
            .FirstOrDefaultAsync(o => o.Repository == repository && o.HeadSha == headSha);
    }

    public async Task<IReadOnlyList<Observation>> GetRecentFailuresAsync(string repository, int count = 20)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        return await context.Observations
            .Where(o => o.Repository == repository && o.BuildStatus == "failure")
            .OrderByDescending(o => o.ReceivedAtUtc)
            .Take(count)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task UpdateAsync(Observation observation)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        context.Observations.Update(observation);
        await context.SaveChangesAsync();
    }
}
