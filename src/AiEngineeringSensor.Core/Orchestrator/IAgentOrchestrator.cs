using AiEngineeringSensor.Core.Models;

namespace AiEngineeringSensor.Core.Orchestrator;

/// <summary>
/// Entry point every connector (GitHub, CI, Jira, ...) calls into.
/// The orchestrator decides what to do with an incoming observation:
/// store it, enrich it, ask the LLM about it, and trigger actions.
/// </summary>
public interface IAgentOrchestrator
{
    Task HandleObservationAsync(Observation observation);

    // Day 2: a build/test result arrived from CI. Gets matched back to the PR
    // observation it belongs to (by repository + head SHA).
    Task HandleBuildResultAsync(BuildResult buildResult);
}
