using AiEngineeringSensor.Core.Models;

namespace AiEngineeringSensor.Core.Storage;

/// <summary>
/// Abstraction over wherever observations get persisted.
/// Day 1: in-memory. Day 4: swap the DI registration for a SQLite/Postgres-backed
/// implementation without touching anything else in the pipeline.
/// </summary>
public interface IObservationStore
{
    Task AddAsync(Observation observation);
    Task<IReadOnlyList<Observation>> GetRecentAsync(int count = 20);
    Task<IReadOnlyList<Observation>> GetByRepositoryAsync(string repository);

    // Day 2: lets the orchestrator find the PR observation a build result
    // belongs to, by matching repository + commit SHA.
    Task<Observation?> FindByRepositoryAndShaAsync(string repository, string headSha);

    // Day 4: feeds RepeatedFailureAnalyzer - recent failed builds for a repo,
    // most recent first.
    Task<IReadOnlyList<Observation>> GetRecentFailuresAsync(string repository, int count = 20);

    // No-op for the in-memory store (Observation is a reference type, so mutating
    // it in place is already visible). SqliteObservationStore (Day 4) actually
    // issues an UPDATE here - kept in the interface from Day 2 so this didn't
    // need to change when that swap happened.
    Task UpdateAsync(Observation observation);
}
