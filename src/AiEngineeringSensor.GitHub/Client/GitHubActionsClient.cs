using System.Text.Json;
using AiEngineeringSensor.GitHub.Models;

namespace AiEngineeringSensor.GitHub.Client;

/// <summary>
/// Thin wrapper over the subset of the GitHub REST API needed to pull job
/// results and raw logs for a completed workflow run. The webhook payload
/// alone doesn't include log content - this is what fetches it.
///
/// Needs a token configured via GitHub:ApiToken with "actions:read"
/// (fine-grained PAT) or "repo" (classic PAT) scope. BaseAddress and auth
/// headers are set up where this is registered in Program.cs.
/// </summary>
public class GitHubActionsClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;

    public GitHubActionsClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<WorkflowJob>> GetRunJobsAsync(
        string owner, string repo, long runId, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync(
            $"repos/{owner}/{repo}/actions/runs/{runId}/jobs", cancellationToken);
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        var result = JsonSerializer.Deserialize<WorkflowJobsResponse>(json, JsonOptions);
        return result?.Jobs ?? new List<WorkflowJob>();
    }

    public async Task<string> GetJobLogsAsync(
        string owner, string repo, long jobId, CancellationToken cancellationToken = default)
    {
        // GitHub responds with a redirect to a short-lived blob URL serving the
        // raw log as plain text. HttpClient follows redirects by default, so
        // this just comes back as the log body.
        var response = await _httpClient.GetAsync(
            $"repos/{owner}/{repo}/actions/jobs/{jobId}/logs", cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }
}
