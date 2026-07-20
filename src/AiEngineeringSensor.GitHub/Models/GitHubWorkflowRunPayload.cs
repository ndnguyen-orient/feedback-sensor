using System.Text.Json.Serialization;

namespace AiEngineeringSensor.GitHub.Models;

// Only the fields the sensor uses on Day 2. Note RepositoryData is reused from
// GitHubPullRequestPayload.cs - same shape, same namespace, no need to duplicate it.

public class GitHubWorkflowRunPayload
{
    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("workflow_run")]
    public WorkflowRunData WorkflowRun { get; set; } = new();

    [JsonPropertyName("repository")]
    public RepositoryData Repository { get; set; } = new();
}

public class WorkflowRunData
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("head_sha")]
    public string HeadSha { get; set; } = string.Empty;

    // Only meaningful once status == "completed": success, failure, cancelled,
    // skipped, timed_out, action_required, ...
    [JsonPropertyName("conclusion")]
    public string? Conclusion { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("html_url")]
    public string HtmlUrl { get; set; } = string.Empty;

    [JsonPropertyName("updated_at")]
    public DateTime UpdatedAt { get; set; }
}
