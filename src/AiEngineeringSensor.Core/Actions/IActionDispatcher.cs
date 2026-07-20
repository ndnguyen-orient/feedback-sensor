using AiEngineeringSensor.Core.Models;

namespace AiEngineeringSensor.Core.Actions;

/// <summary>
/// Turns a diagnosed Observation into something a human actually sees - a PR
/// comment today, potentially a Jira ticket or Slack message later. Core only
/// depends on this interface; the GitHub implementation lives in the GitHub
/// connector project, same pattern as IAiDiagnosisService in Day 3.
/// </summary>
public interface IActionDispatcher
{
    Task DispatchAsync(Observation observation, CancellationToken cancellationToken = default);
}
