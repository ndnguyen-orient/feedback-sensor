using System.Text.Json;
using AiEngineeringSensor.Core.Models;
using AiEngineeringSensor.GitHub.Client;
using AiEngineeringSensor.GitHub.Parsing;
using Microsoft.Extensions.Logging;

namespace AiEngineeringSensor.GitHub;

/// <summary>
/// Handles the "workflow_run" webhook end to end: parse the payload, fetch the
/// jobs for that run, download and parse each job's logs, and aggregate it all
/// into a connector-agnostic BuildResult for the orchestrator.
/// </summary>
public class GitHubActionsEventHandler
{
    private readonly GitHubActionsClient _client;
    private readonly ILogger<GitHubActionsEventHandler> _logger;

    public GitHubActionsEventHandler(GitHubActionsClient client, ILogger<GitHubActionsEventHandler> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<BuildResult?> HandleWorkflowRunEventAsync(string rawJsonPayload)
    {
        var payload = JsonSerializer.Deserialize<Models.GitHubWorkflowRunPayload>(rawJsonPayload);

        if (payload is null || !string.Equals(payload.Action, "completed", StringComparison.OrdinalIgnoreCase))
        {
            // Ignore "requested" / "in_progress" - we only care once there's a conclusion.
            return null;
        }

        var run = payload.WorkflowRun;
        var fullName = payload.Repository.FullName;
        var separatorIndex = fullName.IndexOf('/');

        if (separatorIndex < 0)
        {
            _logger.LogWarning("Could not parse owner/repo from '{FullName}'", fullName);
            return null;
        }

        var owner = fullName[..separatorIndex];
        var repo = fullName[(separatorIndex + 1)..];

        var buildResult = new BuildResult
        {
            Repository = fullName,
            HeadSha = run.HeadSha,
            WorkflowName = run.Name,
            Conclusion = run.Conclusion ?? "unknown",
            RunUrl = run.HtmlUrl,
            RunId = run.Id,
            CompletedAtUtc = run.UpdatedAt
        };

        List<Models.WorkflowJob> jobs;
        try
        {
            jobs = await _client.GetRunJobsAsync(owner, repo, run.Id);
        }
        catch (HttpRequestException ex)
        {
            // Still return the top-level conclusion even if we can't get job
            // detail (e.g. token missing scope, run belongs to a repo we can't
            // reach) - degrade gracefully rather than losing the signal entirely.
            _logger.LogWarning(ex, "Failed to fetch jobs for run {RunId} on {Repo}", run.Id, fullName);
            return buildResult;
        }

        foreach (var job in jobs)
        {
            string logText;
            try
            {
                logText = await _client.GetJobLogsAsync(owner, repo, job.Id);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Failed to fetch logs for job {JobId} on {Repo}", job.Id, fullName);
                continue;
            }

            var parsed = DotnetTestLogParser.Parse(logText);
            buildResult.PassedCount += parsed.PassedCount;
            buildResult.FailedCount += parsed.FailedCount;
            buildResult.SkippedCount += parsed.SkippedCount;
            buildResult.FailedTests.AddRange(parsed.FailedTests);
        }

        return buildResult;
    }
}
