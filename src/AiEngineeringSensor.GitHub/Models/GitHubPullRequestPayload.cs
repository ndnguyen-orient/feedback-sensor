using System.Text.Json.Serialization;

namespace AiEngineeringSensor.GitHub.Models;

// Only the fields the sensor actually uses on Day 1. GitHub's real payload has
// far more - extend these classes as later days need more signal (labels,
// reviewers, diff stats, etc).

public class GitHubPullRequestPayload
{
    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("number")]
    public int Number { get; set; }

    [JsonPropertyName("pull_request")]
    public PullRequestData PullRequest { get; set; } = new();

    [JsonPropertyName("repository")]
    public RepositoryData Repository { get; set; } = new();

    [JsonPropertyName("sender")]
    public SenderData Sender { get; set; } = new();
}

public class PullRequestData
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("html_url")]
    public string HtmlUrl { get; set; } = string.Empty;

    [JsonPropertyName("head")]
    public BranchData Head { get; set; } = new();

    [JsonPropertyName("base")]
    public BranchData Base { get; set; } = new();
}

public class BranchData
{
    [JsonPropertyName("ref")]
    public string Ref { get; set; } = string.Empty;

    [JsonPropertyName("sha")]
    public string Sha { get; set; } = string.Empty;
}

public class RepositoryData
{
    [JsonPropertyName("full_name")]
    public string FullName { get; set; } = string.Empty;
}

public class SenderData
{
    [JsonPropertyName("login")]
    public string Login { get; set; } = string.Empty;
}
