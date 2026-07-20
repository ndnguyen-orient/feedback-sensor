using System.Collections.Concurrent;
using AiEngineeringSensor.Core.Models;

namespace AiEngineeringSensor.Core.Storage;

/// <summary>
/// Day 1 placeholder store. Good enough to prove the pipeline works end to end;
/// gets replaced with a real database on Day 4 once you need history across restarts.
/// </summary>
public class InMemoryObservationStore : IObservationStore
{
    private readonly ConcurrentBag<Observation> _observations = new();

    public Task AddAsync(Observation observation)
    {
        _observations.Add(observation);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Observation>> GetRecentAsync(int count = 20)
    {
        IReadOnlyList<Observation> result = _observations
            .OrderByDescending(o => o.ReceivedAtUtc)
            .Take(count)
            .ToList();

        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<Observation>> GetByRepositoryAsync(string repository)
    {
        IReadOnlyList<Observation> result = _observations
            .Where(o => string.Equals(o.Repository, repository, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(o => o.ReceivedAtUtc)
            .ToList();

        return Task.FromResult(result);
    }

    public Task<Observation?> FindByRepositoryAndShaAsync(string repository, string headSha)
    {
        var match = _observations.FirstOrDefault(o =>
            string.Equals(o.Repository, repository, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(o.HeadSha, headSha, StringComparison.OrdinalIgnoreCase));

        return Task.FromResult(match);
    }

    public Task<IReadOnlyList<Observation>> GetRecentFailuresAsync(string repository, int count = 20)
    {
        IReadOnlyList<Observation> result = _observations
            .Where(o =>
                string.Equals(o.Repository, repository, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(o.BuildStatus, "failure", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(o => o.ReceivedAtUtc)
            .Take(count)
            .ToList();

        return Task.FromResult(result);
    }

    public Task UpdateAsync(Observation observation)
    {
        // See interface remarks: nothing to do for the in-memory store.
        return Task.CompletedTask;
    }
}
