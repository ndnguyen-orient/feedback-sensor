using System.Text.Json.Serialization;

namespace AiEngineeringSensor.GitHub.Models;

// GET /repos/{owner}/{repo}/actions/runs/{run_id}/jobs
public class WorkflowJobsResponse
{
    [JsonPropertyName("total_count")]
    public int TotalCount { get; set; }

    [JsonPropertyName("jobs")]
    public List<WorkflowJob> Jobs { get; set; } = new();
}

public class WorkflowJob
{
    [JsonPropertyName("id")]
    public long Id { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("conclusion")]
    public string? Conclusion { get; set; }
}
