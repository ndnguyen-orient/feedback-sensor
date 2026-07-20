using System.Net.Http.Json;

namespace AiEngineeringSensor.GitHub.Client;

/// <summary>
/// Thin wrapper over the GitHub REST API endpoint needed to post PR comments.
/// A PR is an issue under the hood on GitHub, so this hits the issues/comments
/// endpoint. Same authenticated api.github.com client pattern as
/// GitHubActionsClient (Day 2) - different concern (posting vs. reading), so
/// it's a separate typed client rather than growing that one further.
/// </summary>
public class GitHubPullRequestClient
{
    private readonly HttpClient _httpClient;

    public GitHubPullRequestClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task PostIssueCommentAsync(
        string owner, string repo, int issueNumber, string body, CancellationToken cancellationToken = default)
    {
        var payload = new { body };
        var response = await _httpClient.PostAsJsonAsync(
            $"repos/{owner}/{repo}/issues/{issueNumber}/comments", payload, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
