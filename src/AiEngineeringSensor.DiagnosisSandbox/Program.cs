using AiEngineeringSensor.Ai;
using AiEngineeringSensor.Core.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

// Tests the Claude integration in isolation - no webhook, no GitHub API,
// just: build a fake failing Observation, ask Claude to diagnose it, print
// the result. Useful for checking your API key and prompt before wiring up
// the full pipeline.
//
// Set your key first:
//   PowerShell:  $env:ANTHROPIC_API_KEY = "sk-ant-..."
//   bash:        export ANTHROPIC_API_KEY="sk-ant-..."
//
// Usage: dotnet run --project src/AiEngineeringSensor.DiagnosisSandbox

var apiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.WriteLine("Set ANTHROPIC_API_KEY before running this tool.");
    Console.WriteLine("  PowerShell: $env:ANTHROPIC_API_KEY = \"sk-ant-...\"");
    return 1;
}

var options = new ClaudeOptions
{
    ApiKey = apiKey,
    Model = "claude-sonnet-5",
    MaxTokens = 1024
};

using var httpClient = new HttpClient { BaseAddress = new Uri("https://api.anthropic.com/") };
var diagnosisService = new ClaudeDiagnosisService(
    httpClient,
    Options.Create(options),
    NullLogger<ClaudeDiagnosisService>.Instance);

// Mirrors the kind of Observation Day 2's GitHubActionsEventHandler would
// have produced after a real failing build.
var observation = new Observation
{
    Source = "github.workflow_run",
    Action = "completed",
    Repository = "dao/example-repo",
    PullRequestNumber = 42,
    PullRequestTitle = "Refactor order repository interface",
    PullRequestUrl = "https://github.com/dao/example-repo/pull/42",
    HeadBranch = "refactor/order-repo-interface",
    BaseBranch = "main",
    TriggeredBy = "dao",
    BuildStatus = "failure",
    TestSummary = "Passed: 40, Failed: 2, Skipped: 0 | Failing: " +
        "OrderServiceTests.Should_Throw_When_Repository_Null, " +
        "OrderServiceTests.Should_Return_NotFound_When_Order_Missing"
};

Console.WriteLine("Asking Claude to diagnose a sample build failure...");
Console.WriteLine();

var diagnosis = await diagnosisService.DiagnoseAsync(observation);

Console.WriteLine(diagnosis ?? "(no diagnosis returned - check the warnings logged above)");

return 0;
