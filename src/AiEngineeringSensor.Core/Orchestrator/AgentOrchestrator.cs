using AiEngineeringSensor.Core.Actions;
using AiEngineeringSensor.Core.Analysis;
using AiEngineeringSensor.Core.Diagnosis;
using AiEngineeringSensor.Core.Models;
using AiEngineeringSensor.Core.Storage;
using Microsoft.Extensions.Logging;

namespace AiEngineeringSensor.Core.Orchestrator;

/// <summary>
/// Day 1: receive an observation, store it, log it.
/// Day 2: also correlate incoming build results back to the PR observation.
/// Day 3: on a build failure, ask Claude for a diagnosis and attach it.
/// Day 4: before diagnosing, check whether any of the failing tests have
///        failed recently too, and feed that context into the diagnosis.
/// Day 5: once a diagnosis exists, dispatch it (PR comment today).
/// </summary>
public class AgentOrchestrator : IAgentOrchestrator
{
    private readonly IObservationStore _store;
    private readonly IAiDiagnosisService _diagnosisService;
    private readonly IActionDispatcher _actionDispatcher;
    private readonly ILogger<AgentOrchestrator> _logger;

    public AgentOrchestrator(
        IObservationStore store,
        IAiDiagnosisService diagnosisService,
        IActionDispatcher actionDispatcher,
        ILogger<AgentOrchestrator> logger)
    {
        _store = store;
        _diagnosisService = diagnosisService;
        _actionDispatcher = actionDispatcher;
        _logger = logger;
    }

    public async Task HandleObservationAsync(Observation observation)
    {
        await _store.AddAsync(observation);

        _logger.LogInformation(
            "Observation stored: {Repository} PR#{PrNumber} \"{Title}\" action={Action} by {User}",
            observation.Repository,
            observation.PullRequestNumber,
            observation.PullRequestTitle,
            observation.Action,
            observation.TriggeredBy);
    }

    public async Task HandleBuildResultAsync(BuildResult buildResult)
    {
        var observation = await _store.FindByRepositoryAndShaAsync(buildResult.Repository, buildResult.HeadSha);

        if (observation is null)
        {
            // The build finished before (or without) a matching PR observation -
            // e.g. a push straight to main, or the PR webhook hasn't arrived yet.
            // Store it standalone rather than dropping the signal on the floor.
            _logger.LogWarning(
                "No matching PR observation for {Repository}@{Sha} - storing build result standalone",
                buildResult.Repository, buildResult.HeadSha);

            observation = new Observation
            {
                Source = "github.workflow_run",
                Action = "completed",
                Repository = buildResult.Repository,
                HeadSha = buildResult.HeadSha,
                ReceivedAtUtc = DateTime.UtcNow
            };
            await _store.AddAsync(observation);
        }

        observation.BuildStatus = buildResult.Conclusion;
        observation.TestSummary = BuildTestSummaryText(buildResult);
        observation.FailedTestNamesRaw = string.Join(",", buildResult.FailedTests.Select(t => t.TestName));
        await _store.UpdateAsync(observation);

        _logger.LogInformation(
            "Build result attached: {Repository}@{Sha} conclusion={Conclusion} passed={Passed} failed={Failed}",
            buildResult.Repository,
            buildResult.HeadSha,
            buildResult.Conclusion,
            buildResult.PassedCount,
            buildResult.FailedCount);

        // Day 3: only worth asking the LLM when there's actually a failure to
        // explain - no point spending tokens diagnosing a green build.
        if (string.Equals(buildResult.Conclusion, "failure", StringComparison.OrdinalIgnoreCase))
        {
            // Day 4: has any of this build's failing tests failed recently too?
            // Query includes the observation we just saved, so a test failing
            // for the first time here won't falsely count as "repeated" yet.
            var recentFailures = await _store.GetRecentFailuresAsync(buildResult.Repository, count: 20);
            var currentFailingTests = buildResult.FailedTests.Select(t => t.TestName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var repeats = RepeatedFailureAnalyzer.Aggregate(recentFailures)
                .Where(r => currentFailingTests.Contains(r.TestName))
                .ToList();

            if (repeats.Count > 0)
            {
                observation.RepeatedFailuresNote = BuildRepeatedFailuresNote(repeats);
                await _store.UpdateAsync(observation);

                _logger.LogInformation(
                    "Repeated failures detected for {Repository}: {Tests}",
                    buildResult.Repository,
                    string.Join(", ", repeats.Select(r => $"{r.TestName} x{r.OccurrenceCount}")));
            }

            var diagnosis = await _diagnosisService.DiagnoseAsync(observation);

            if (diagnosis is not null)
            {
                observation.AiDiagnosis = diagnosis;
                await _store.UpdateAsync(observation);

                _logger.LogInformation(
                    "AI diagnosis attached for {Repository}@{Sha}",
                    observation.Repository, observation.HeadSha);

                // Day 5: get the diagnosis in front of a human. The dispatcher
                // itself decides whether there's actually anywhere to send it
                // (e.g. no matching PR) - the orchestrator doesn't need to know.
                await _actionDispatcher.DispatchAsync(observation);
            }
        }
    }

    private static string BuildRepeatedFailuresNote(IReadOnlyList<RepeatedFailure> repeats)
    {
        var lines = repeats.Select(r =>
            $"- {r.TestName}: failed {r.OccurrenceCount} times recently (last seen {r.LastSeenUtc:u})");

        return "Repeated failures - these tests have failed before, not just in this build:\n"
            + string.Join("\n", lines);
    }

    private static string BuildTestSummaryText(BuildResult buildResult)
    {
        if (buildResult.PassedCount == 0 && buildResult.FailedCount == 0 && buildResult.SkippedCount == 0)
        {
            // No test summary could be parsed from the logs (or there were no
            // job logs to parse) - fall back to just the top-level conclusion.
            return $"Workflow '{buildResult.WorkflowName}' concluded: {buildResult.Conclusion}";
        }

        var summary = $"Passed: {buildResult.PassedCount}, Failed: {buildResult.FailedCount}, Skipped: {buildResult.SkippedCount}";

        if (buildResult.FailedTests.Count > 0)
        {
            var names = string.Join(", ", buildResult.FailedTests.Select(t => t.TestName));
            summary += $" | Failing: {names}";
        }

        return summary;
    }
}
