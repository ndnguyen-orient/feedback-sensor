using System.Text.Json;
using AiEngineeringSensor.Core.Models;
using AiEngineeringSensor.GitHub.Models;

namespace AiEngineeringSensor.GitHub;

/// <summary>
/// Translates GitHub's wire format into the connector-agnostic Observation model
/// the rest of the system works with. This is the only class that needs to know
/// what a GitHub payload looks like.
/// </summary>
public class GitHubEventMapper
{
    private static readonly HashSet<string> RelevantActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "opened", "synchronize", "reopened"
    };

    public Observation? MapPullRequestEvent(string rawJsonPayload)
    {
        var payload = JsonSerializer.Deserialize<GitHubPullRequestPayload>(rawJsonPayload);

        if (payload is null || !RelevantActions.Contains(payload.Action))
        {
            return null;
        }

        return new Observation
        {
            Source = "github.pull_request",
            Action = payload.Action,
            Repository = payload.Repository.FullName,
            PullRequestNumber = payload.Number,
            PullRequestTitle = payload.PullRequest.Title,
            PullRequestUrl = payload.PullRequest.HtmlUrl,
            HeadBranch = payload.PullRequest.Head.Ref,
            HeadSha = payload.PullRequest.Head.Sha,
            BaseBranch = payload.PullRequest.Base.Ref,
            TriggeredBy = payload.Sender.Login,
            ReceivedAtUtc = DateTime.UtcNow
        };
    }
}
