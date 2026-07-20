using System.Net.Http.Headers;
using AiEngineeringSensor.Ai;
using AiEngineeringSensor.Core.Actions;
using AiEngineeringSensor.Core.Analysis;
using AiEngineeringSensor.Core.Diagnosis;
using AiEngineeringSensor.Core.Orchestrator;
using AiEngineeringSensor.Core.Storage;
using AiEngineeringSensor.Data;
using AiEngineeringSensor.GitHub;
using AiEngineeringSensor.GitHub.Client;
using AiEngineeringSensor.GitHub.Security;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Shared by both GitHub REST clients below (Actions log fetching, PR comments) -
// same base address and PAT, just different endpoints.
void ConfigureGitHubClient(IServiceProvider serviceProvider, HttpClient client)
{
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var token = configuration["GitHub:ApiToken"];

    client.BaseAddress = new Uri("https://api.github.com/");
    client.DefaultRequestHeaders.UserAgent.ParseAdd("AiEngineeringSensor/0.1");
    client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

    if (!string.IsNullOrWhiteSpace(token))
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }
}

// Day 4: SQLite-backed persistence, replacing the Day 1 in-memory store.
// InMemoryObservationStore still exists in Core if you want it back for
// quick local testing - just swap this one registration.
var connectionString = builder.Configuration.GetConnectionString("Sensor")
    ?? "Data Source=ai-engineering-sensor.db";
builder.Services.AddDbContextFactory<ObservationDbContext>(options => options.UseSqlite(connectionString));
builder.Services.AddSingleton<IObservationStore, SqliteObservationStore>();

builder.Services.AddSingleton<IAgentOrchestrator, AgentOrchestrator>();
builder.Services.AddSingleton<GitHubWebhookValidator>();
builder.Services.AddSingleton<GitHubEventMapper>();

// Day 2: authenticated client for pulling job logs from the GitHub REST API.
// Needs a PAT with actions:read (fine-grained) or repo (classic) scope,
// configured via GitHub:ApiToken. Day 5 also needs "Pull requests: write" on
// that same token to post comments - see GitHubPullRequestClient below.
builder.Services.AddHttpClient<GitHubActionsClient>(ConfigureGitHubClient);
builder.Services.AddScoped<GitHubActionsEventHandler>();

// Day 3: Claude-backed diagnosis service. IAiDiagnosisService lives in Core;
// this is the only place that knows the implementation is Claude specifically.
builder.Services.Configure<ClaudeOptions>(builder.Configuration.GetSection(ClaudeOptions.SectionName));
builder.Services.AddHttpClient<IAiDiagnosisService, ClaudeDiagnosisService>(client =>
{
    client.BaseAddress = new Uri("https://api.anthropic.com/");
});

// Day 5: posts the diagnosis as a PR comment. IActionDispatcher lives in
// Core; GitHubPrCommentDispatcher is the only implementation so far.
// Transient (not Scoped) because AgentOrchestrator is a Singleton and injects
// this directly - same reasoning as IAiDiagnosisService above.
builder.Services.AddHttpClient<GitHubPullRequestClient>(ConfigureGitHubClient);
builder.Services.AddTransient<IActionDispatcher, GitHubPrCommentDispatcher>();

var app = builder.Build();

// Day 4: make sure the SQLite schema exists before accepting traffic. Fine
// for an MVP; a real deployment should use EF Core migrations instead of
// EnsureCreated so schema changes are tracked and reversible.
using (var scope = app.Services.CreateScope())
{
    var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<ObservationDbContext>>();
    await using var context = await contextFactory.CreateDbContextAsync();
    await context.Database.EnsureCreatedAsync();
}

// Day 5: serves wwwroot/index.html at "/" - the minimal dashboard.
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "ai-engineering-sensor" }));

// Day 1: this endpoint is the entire "sensor" - it receives a GitHub PR event,
// validates it actually came from GitHub, maps it to an Observation, and hands
// it to the orchestrator. Everything downstream (AI diagnosis, PR comments,
// Jira tickets) plugs into the orchestrator without this endpoint changing.
app.MapPost("/webhooks/github", async (
    HttpRequest request,
    GitHubWebhookValidator validator,
    GitHubEventMapper mapper,
    GitHubActionsEventHandler actionsHandler,
    IAgentOrchestrator orchestrator,
    ILogger<Program> logger) =>
{
    string rawBody;
    using (var reader = new StreamReader(request.Body))
    {
        rawBody = await reader.ReadToEndAsync();
    }

    var signature = request.Headers["X-Hub-Signature-256"].ToString();
    if (!validator.IsValid(rawBody, signature))
    {
        logger.LogWarning("Rejected GitHub webhook: missing or invalid signature");
        return Results.Unauthorized();
    }

    var eventType = request.Headers["X-GitHub-Event"].ToString();
    logger.LogInformation("Received GitHub event: {EventType}", eventType);

    switch (eventType.ToLowerInvariant())
    {
        case "pull_request":
        {
            var observation = mapper.MapPullRequestEvent(rawBody);
            if (observation is null)
            {
                return Results.Ok(new { status = "ignored", reason = "unsupported pull_request action" });
            }

            await orchestrator.HandleObservationAsync(observation);
            return Results.Ok(new { status = "accepted", prNumber = observation.PullRequestNumber });
        }

        case "workflow_run":
        {
            // Day 2: CI finished - fetch job logs, parse test results, correlate
            // back to the PR observation from Day 1 by repository + head SHA.
            var buildResult = await actionsHandler.HandleWorkflowRunEventAsync(rawBody);
            if (buildResult is null)
            {
                return Results.Ok(new { status = "ignored", reason = "workflow not completed yet" });
            }

            await orchestrator.HandleBuildResultAsync(buildResult);
            return Results.Ok(new
            {
                status = "accepted",
                conclusion = buildResult.Conclusion,
                passed = buildResult.PassedCount,
                failed = buildResult.FailedCount
            });
        }

        default:
            // Ping events, issue comments, etc. are acknowledged but ignored so
            // GitHub doesn't keep retrying them.
            return Results.Ok(new { status = "ignored", eventType });
    }
});

// Backs the "Recent Observations" table on the Day 5 dashboard (and is handy
// to curl directly too).
app.MapGet("/observations/recent", async (IObservationStore store) =>
{
    var recent = await store.GetRecentAsync(20);
    return Results.Ok(recent);
});

// Day 4: which tests have failed more than once recently for this repo.
// Same aggregation the orchestrator uses to enrich the Claude prompt.
// Also what the Day 5 dashboard's "Repeated Failures" panel calls.
app.MapGet("/observations/repeated-failures", async (string repository, IObservationStore store) =>
{
    var recentFailures = await store.GetRecentFailuresAsync(repository, count: 50);
    var repeats = RepeatedFailureAnalyzer.Aggregate(recentFailures);
    return Results.Ok(repeats);
});

app.Run();
