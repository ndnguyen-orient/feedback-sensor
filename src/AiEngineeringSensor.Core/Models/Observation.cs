namespace AiEngineeringSensor.Core.Models;

/// <summary>
/// A single unit of signal captured from a connector (GitHub, CI, etc.).
/// This is the "event" that flows: connector -> orchestrator -> AI -> action.
///
/// Day 1: only the GitHub PR fields are populated.
/// Day 2: BuildStatus / TestSummary / FailedTestNamesRaw get filled in from CI webhooks.
/// Day 3: AiDiagnosis gets filled in by the LLM.
/// Day 4: RepeatedFailuresNote gets filled in when a failing test has shown up before.
/// </summary>
public class Observation
{
    public Guid Id { get; init; } = Guid.NewGuid();

    // Where this observation came from, e.g. "github.pull_request"
    public string Source { get; set; } = string.Empty;

    // The raw event action, e.g. "opened", "synchronize", "reopened"
    public string Action { get; set; } = string.Empty;

    public string Repository { get; set; } = string.Empty;
    public int PullRequestNumber { get; set; }
    public string PullRequestTitle { get; set; } = string.Empty;
    public string PullRequestUrl { get; set; } = string.Empty;
    public string HeadBranch { get; set; } = string.Empty;
    public string HeadSha { get; set; } = string.Empty;
    public string BaseBranch { get; set; } = string.Empty;
    public string TriggeredBy { get; set; } = string.Empty;

    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;

    // Populated by later stages of the pipeline (Day 2+)
    public string? BuildStatus { get; set; }
    public string? TestSummary { get; set; }
    public string? AiDiagnosis { get; set; }

    // Day 4: comma-separated failing test names for this build, kept as a flat
    // string rather than a separate table - simplest thing that lets the
    // repeated-failure analyzer compare test names across observations without
    // relational modeling this early. Use GetFailedTestNames() to read it back.
    public string? FailedTestNamesRaw { get; set; }

    // Day 4: set when one or more of this build's failing tests have also
    // failed in recent history for the same repository. Fed into the Claude
    // prompt as extra context ("this isn't the first time").
    public string? RepeatedFailuresNote { get; set; }

    public IReadOnlyList<string> GetFailedTestNames() =>
        string.IsNullOrWhiteSpace(FailedTestNamesRaw)
            ? Array.Empty<string>()
            : FailedTestNamesRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
