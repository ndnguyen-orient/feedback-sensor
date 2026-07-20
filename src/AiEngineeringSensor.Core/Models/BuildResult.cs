namespace AiEngineeringSensor.Core.Models;

/// <summary>
/// The connector-agnostic result of a CI run. Today this only gets populated by
/// the GitHub Actions connector, but nothing here is GitHub-specific - a future
/// Jenkins or Azure Pipelines connector could produce the exact same shape.
/// </summary>
public class BuildResult
{
    public string Repository { get; set; } = string.Empty;
    public string HeadSha { get; set; } = string.Empty;
    public string WorkflowName { get; set; } = string.Empty;

    // "success", "failure", "cancelled", "skipped", ... (mirrors GitHub's conclusion values)
    public string Conclusion { get; set; } = string.Empty;

    public string RunUrl { get; set; } = string.Empty;
    public long RunId { get; set; }
    public DateTime CompletedAtUtc { get; set; }

    public int PassedCount { get; set; }
    public int FailedCount { get; set; }
    public int SkippedCount { get; set; }
    public List<TestFailure> FailedTests { get; set; } = new();
}

public class TestFailure
{
    public string TestName { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
}
