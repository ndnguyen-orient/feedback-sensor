using System.Text;
using AiEngineeringSensor.Core.Actions;
using AiEngineeringSensor.Core.Models;
using AiEngineeringSensor.GitHub.Client;
using Microsoft.Extensions.Logging;

namespace AiEngineeringSensor.GitHub;

/// <summary>
/// Day 5: posts the AI diagnosis as a comment on the PR it belongs to.
/// Skips silently (with a log line) when there's nothing to post - no PR to
/// comment on, or no diagnosis yet - same graceful-degradation posture as the
/// rest of the pipeline.
/// </summary>
public class GitHubPrCommentDispatcher : IActionDispatcher
{
    private readonly GitHubPullRequestClient _client;
    private readonly ILogger<GitHubPrCommentDispatcher> _logger;

    public GitHubPrCommentDispatcher(GitHubPullRequestClient client, ILogger<GitHubPrCommentDispatcher> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task DispatchAsync(Observation observation, CancellationToken cancellationToken = default)
    {
        if (observation.PullRequestNumber <= 0)
        {
            // This build result never got matched to a PR observation (Day 2's
            // standalone-observation path) - nowhere to post a comment.
            _logger.LogInformation(
                "Skipping PR comment for {Repository}@{Sha} - no associated PR",
                observation.Repository, observation.HeadSha);
            return;
        }

        if (string.IsNullOrWhiteSpace(observation.AiDiagnosis))
        {
            _logger.LogInformation(
                "Skipping PR comment for {Repository}#{PrNumber} - no diagnosis available",
                observation.Repository, observation.PullRequestNumber);
            return;
        }

        var separatorIndex = observation.Repository.IndexOf('/');
        if (separatorIndex < 0)
        {
            _logger.LogWarning("Could not parse owner/repo from '{Repository}'", observation.Repository);
            return;
        }

        var owner = observation.Repository[..separatorIndex];
        var repo = observation.Repository[(separatorIndex + 1)..];
        var commentBody = FormatComment(observation);

        try
        {
            await _client.PostIssueCommentAsync(owner, repo, observation.PullRequestNumber, commentBody, cancellationToken);

            _logger.LogInformation(
                "Posted diagnosis comment to {Repository}#{PrNumber}",
                observation.Repository, observation.PullRequestNumber);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                ex, "Failed to post PR comment for {Repository}#{PrNumber}",
                observation.Repository, observation.PullRequestNumber);
        }
    }

    private static string FormatComment(Observation observation)
    {
        var sb = new StringBuilder();
        sb.AppendLine("### 🤖 AI Engineering Sensor");
        sb.AppendLine();
        sb.AppendLine($"Build **{observation.BuildStatus}** — {observation.TestSummary}");
        sb.AppendLine();
        sb.AppendLine(observation.AiDiagnosis);

        if (!string.IsNullOrWhiteSpace(observation.RepeatedFailuresNote))
        {
            sb.AppendLine();
            sb.AppendLine("<details><summary>Repeated failure history</summary>");
            sb.AppendLine();
            sb.AppendLine(observation.RepeatedFailuresNote);
            sb.AppendLine();
            sb.AppendLine("</details>");
        }

        return sb.ToString();
    }
}
