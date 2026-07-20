using AiEngineeringSensor.Core.Models;

namespace AiEngineeringSensor.Core.Analysis;

public record RepeatedFailure(string TestName, int OccurrenceCount, DateTime LastSeenUtc);

/// <summary>
/// Day 4: "remember previous failures, show repeated issues" - this is the
/// whole of that logic. Pure function over a list of failed observations, no
/// storage or I/O of its own, so it's trivial to unit test.
/// </summary>
public static class RepeatedFailureAnalyzer
{
    public static IReadOnlyList<RepeatedFailure> Aggregate(
        IEnumerable<Observation> failedObservations, int minOccurrences = 2)
    {
        var byTestName = new Dictionary<string, (int Count, DateTime LastSeen)>(StringComparer.OrdinalIgnoreCase);

        foreach (var observation in failedObservations)
        {
            foreach (var testName in observation.GetFailedTestNames())
            {
                if (byTestName.TryGetValue(testName, out var existing))
                {
                    var lastSeen = existing.LastSeen > observation.ReceivedAtUtc
                        ? existing.LastSeen
                        : observation.ReceivedAtUtc;
                    byTestName[testName] = (existing.Count + 1, lastSeen);
                }
                else
                {
                    byTestName[testName] = (1, observation.ReceivedAtUtc);
                }
            }
        }

        return byTestName
            .Where(kvp => kvp.Value.Count >= minOccurrences)
            .OrderByDescending(kvp => kvp.Value.Count)
            .Select(kvp => new RepeatedFailure(kvp.Key, kvp.Value.Count, kvp.Value.LastSeen))
            .ToList();
    }
}
