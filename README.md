# AI Engineering Sensor — Day 5

An agentic AI feedback loop for software engineering: GitHub PR → build → tests →
observation → AI diagnosis → PR comment. **This completes the original 5-day
plan**: webhooks, GitHub Actions log parsing, Claude diagnosis, durable SQLite
storage with repeated-failure detection, and now an automatic PR comment plus
a minimal live dashboard.

## What's here

```
AiEngineeringSensor.sln
src/
  AiEngineeringSensor.Core/       Domain models + orchestrator (connector-agnostic)
    Models/Observation.cs                Day 4: + FailedTestNamesRaw, RepeatedFailuresNote
    Models/BuildResult.cs                Day 2: CI result + failing tests
    Diagnosis/IAiDiagnosisService.cs     Day 3: abstraction Core depends on
    Analysis/RepeatedFailureAnalyzer.cs  Day 4: "remember previous failures"
    Actions/IActionDispatcher.cs         Day 5: abstraction Core depends on
    Orchestrator/IAgentOrchestrator.cs, AgentOrchestrator.cs
    Storage/IObservationStore.cs, InMemoryObservationStore.cs
  AiEngineeringSensor.GitHub/     GitHub connector (the only project that knows
                                   what a GitHub payload looks like)
    Security/GitHubWebhookValidator.cs   HMAC-SHA256 signature check
    Models/GitHubPullRequestPayload.cs   PR webhook POCOs
    Models/GitHubWorkflowRunPayload.cs   Day 2: workflow_run webhook POCOs
    Models/WorkflowJob.cs                Day 2: jobs API response POCOs
    Client/GitHubActionsClient.cs        Day 2: REST client for jobs + logs
    Client/GitHubPullRequestClient.cs    Day 5: REST client for posting comments
    Parsing/DotnetTestLogParser.cs       Day 2: scrapes dotnet test output
    GitHubEventMapper.cs                 Maps PR payload -> Observation
    GitHubActionsEventHandler.cs         Day 2: workflow_run -> BuildResult
    GitHubPrCommentDispatcher.cs         Day 5: Observation -> PR comment
  AiEngineeringSensor.Ai/         Day 3: Claude implementation of IAiDiagnosisService
    ClaudeOptions.cs                     API key / model / max tokens config
    ClaudeDiagnosisService.cs            Prompt building + the actual API call
  AiEngineeringSensor.Data/       Day 4: EF Core + SQLite implementation of IObservationStore
    ObservationDbContext.cs              Observation used directly as the entity
    SqliteObservationStore.cs            IDbContextFactory-based store (singleton-safe)
  AiEngineeringSensor.Api/        ASP.NET Core minimal API - the webhook endpoint
    Program.cs
    wwwroot/index.html                   Day 5: the dashboard
  AiEngineeringSensor.ParserSandbox/     Day 2: test the log parser offline
  AiEngineeringSensor.DiagnosisSandbox/  Day 3: test the Claude call offline
  AiEngineeringSensor.Tests/             xUnit tests for the pure-logic pieces
tools/
  send-test-webhook.ps1           Simulates a signed GitHub PR event locally
  send-test-workflow-run.ps1      Simulates a signed workflow_run event locally
  sample-dotnet-test-log.txt      Fixture log for the ParserSandbox tool
.github/workflows/ci.yml          Build + test + Docker build on every push/PR
Dockerfile                        Multi-stage build, publishes just the Api project
docker-compose.yml                Local containerized run with a persistent volume
.env.example                      Template for docker-compose's secrets
run.ps1                           One-shot local quick start
plan.md                           Project plan and architecture rationale
```

**Why three projects instead of one:** `Core` never references `GitHub`. When
Day 2+ adds a Jira or Slack connector, it becomes its own project next to
`GitHub`, referencing `Core` the same way. The `Api` project just wires
connectors to the orchestrator — it doesn't know about GitHub's JSON shape.
That's the plugin architecture from the platform idea, just not over-engineered
for a single connector yet.

## Running it

Quickest path - checks prerequisites, warns about empty secrets, builds, and
starts the API:

```powershell
./run.ps1
```

Or manually:

```powershell
# from the repository root
dotnet restore
dotnet build
dotnet run --project src/AiEngineeringSensor.Api
```

It'll listen on `http://localhost:5080` (see `Properties/launchSettings.json`).
Check it's alive:

```powershell
curl http://localhost:5080/health
```

Run the test suite (no secrets needed - it only covers the pure-logic pieces):

```powershell
dotnet test
```

## Testing the webhook without a real GitHub repo yet

```powershell
./tools/send-test-webhook.ps1
```

Then check what got captured:

```powershell
curl http://localhost:5080/observations/recent
```

You should see the simulated PR event logged in the console and returned from
`/observations/recent`.

## Wiring up a real GitHub repo

1. Expose your local server publicly for testing. Two options:

   - **ngrok**: `ngrok http 5080` — quick, but the URL changes on every
     restart (paid plan needed for a stable subdomain).
   - **Microsoft dev tunnels**: an anonymous `devtunnel host -p 5080
     --allow-anonymous` also assigns a fresh tunnel per session. For a
     stable URL across restarts, create a named tunnel once and reuse it:

     ```powershell
     devtunnel create ai-sensor -a
     devtunnel port create ai-sensor -p 5080
     devtunnel host ai-sensor         # same URL every session
     ```

     Either way, if the URL does change you have to update the webhook's
     Payload URL and re-set the secret (a PATCH that touches `config` on
     GitHub's side wipes the secret if you don't re-send it).

2. In your repo: **Settings → Webhooks → Add webhook**
   - Payload URL: `https://<your-tunnel-host>/webhooks/github`
   - Content type: `application/json`
   - Secret: match whatever's in `appsettings.Development.json`
     (`GitHub:WebhookSecret`) — don't reuse the placeholder for anything real
   - Events: just "Pull requests" for now (Day 2 adds "Workflow runs")
3. Open a PR (or push a commit to one) and watch the console log / hit
   `/observations/recent`.

For anything beyond local testing, move the secret out of `appsettings.*.json`
into user-secrets (`dotnet user-secrets set "GitHub:WebhookSecret" "..."`) or
an environment variable (`GitHub__WebhookSecret`) — the placeholder file is
fine for Day 1 only.

## Day 2: GitHub Actions (build + test results)

The webhook endpoint now also handles `workflow_run` events. When a workflow
completes, the sensor:
1. Fetches the jobs for that run via the GitHub REST API
2. Downloads each job's raw log
3. Scrapes it for the `dotnet test` pass/fail/skip summary and failing test names
4. Finds the matching PR `Observation` from Day 1 by `Repository + HeadSha` and
   fills in `BuildStatus` / `TestSummary` on it

### 1. Test the log parser offline (no GitHub API needed)

```powershell
dotnet run --project src/AiEngineeringSensor.ParserSandbox
```

This runs `DotnetTestLogParser` against `tools/sample-dotnet-test-log.txt` and
prints the parsed pass/fail counts and failing test names — a fast way to
check the regex holds up before touching real webhooks. Point it at any other
log file with `-- <path>`.

### 2. Create a GitHub token for the Actions API

Fine-grained PAT ([github.com/settings/personal-access-tokens](https://github.com/settings/personal-access-tokens)),
scoped to the repo you're testing with, with **Actions: Read-only** permission.
Put it in `appsettings.Development.json` under `GitHub:ApiToken` (or
user-secrets / `GitHub__ApiToken` env var — same guidance as the webhook secret).

### 3. Register the workflow_run event on the webhook

In the same GitHub webhook config from Day 1, add **"Workflow runs"** to the
events list (alongside "Pull requests").

### 4. Make sure your CI prints a parseable summary

The parser is a regex over `dotnet test` console output, so your workflow
needs to actually run `dotnet test` (default verbosity is fine — the summary
line and failing-test lines are always printed, just not intermediate
progress). If your CI uses `--logger trx` only with no console output, the
regex won't find anything; keep the console logger too.

### 5. Simulate it locally without a real run

```powershell
./tools/send-test-workflow-run.ps1
```

With the default fake owner/repo/run ID, expect a response with
`conclusion: "failure"` but `passed: 0, failed: 0` — the jobs-API call fails
against a repo that doesn't exist, and `GitHubActionsEventHandler` catches
that and returns the top-level conclusion anyway rather than dropping the
event. That's the intended graceful-degradation behavior, not a bug. To see
real numbers, pass `-Owner`, `-Repo`, and `-RunId` for an actual run your
token can read.

### Known limitation

Scraping console log text is inherently fragile against formatting changes.
A more robust upgrade path (not built yet) is to have CI emit a `.trx` or
JUnit XML file as a workflow artifact and parse that structured format
instead of raw text — noted as a comment in `DotnetTestLogParser.cs`.

Note on `--logger trx`: a CI step like
`dotnet test --logger "trx;LogFileName=test-results.trx"` is fine — the trx
logger is *additive*, the default console logger still prints the summary
line the regex needs. The parser only breaks if you disable the console
logger explicitly (e.g. `--logger:none`).

## Day 3: AI diagnosis (Claude)

When a build result comes in with `conclusion: "failure"`, the orchestrator
now calls `IAiDiagnosisService.DiagnoseAsync` and stores the result in
`Observation.AiDiagnosis`. `Core` only knows the interface; the Claude-specific
implementation lives in `AiEngineeringSensor.Ai` and gets wired up as a typed
`HttpClient` in `Program.cs` — same pattern as the GitHub Actions client from
Day 2, so swapping in a different model provider later is a DI registration
change, not a rewrite.

### 1. Test the Claude call in isolation

```powershell
$env:ANTHROPIC_API_KEY = "sk-ant-..."
dotnet run --project src/AiEngineeringSensor.DiagnosisSandbox
```

This builds a fake failing `Observation` (same shape Day 2 would produce) and
prints Claude's diagnosis directly — no webhook, no GitHub API, no signature
validation to fight through. Get this working before wiring up the full path.

### 2. Configure the real pipeline

Put your key in `appsettings.Development.json` under `Claude:ApiKey` (or
user-secrets / `Claude__ApiKey` env var — same guidance as the other secrets
in this project; **never commit a real key to `appsettings.json`**).

### 3. Run the full loop

With the webhook secret, GitHub API token, and Claude API key all configured,
a real failing PR build will now flow all the way through:

```powershell
dotnet run --project src/AiEngineeringSensor.Api
```

```powershell
curl http://localhost:5080/observations/recent
```

Look for `aiDiagnosis` populated on the observation matching your failing PR's
head SHA. If it's `null`, check the console log for a warning — either
`Claude:ApiKey` isn't set, or the API call itself failed (rate limit, invalid
key, etc.) — the orchestrator logs a warning and moves on rather than crashing
the request.

### On model choice

`ClaudeOptions.Model` defaults to `claude-sonnet-5`. If you start calling this
on every build instead of just failures (e.g. to also summarize green builds),
consider switching to a Haiku-tier model for cost — that's a one-line config
change, nothing in the prompt-building or parsing code needs to move.

## Day 4: durable storage + repeated failures

`InMemoryObservationStore` is gone from the DI wiring - `Program.cs` now
registers `SqliteObservationStore`, backed by EF Core. Restarting the API no
longer loses history.

### What changed

- **Storage**: `AiEngineeringSensor.Data` implements `IObservationStore` with
  EF Core + SQLite. It uses `IDbContextFactory<ObservationDbContext>` instead
  of an injected `DbContext`, so the store can stay a `Singleton` (matching
  its Day 1 lifetime, and `AgentOrchestrator`'s) without sharing one
  non-thread-safe `DbContext` across concurrent requests - each method opens
  and disposes its own short-lived context.
- **Schema**: created via `EnsureCreated()` on startup - fine for an MVP,
  called out in the code as a spot to swap for real EF Core migrations
  (`dotnet ef migrations add ...`) before this goes anywhere production-like.
- **Repeated failures**: `Observation` now has `FailedTestNamesRaw` (persisted)
  and `RepeatedFailuresNote` (computed). After a build failure is stored, the
  orchestrator pulls the last 20 failed builds for that repository,
  aggregates failing test names via `RepeatedFailureAnalyzer`, and - if any of
  *this* build's failures have shown up before - attaches a note like:

  ```
  Repeated failures - these tests have failed before, not just in this build:
  - OrderServiceTests.Should_Throw_When_Repository_Null: failed 3 times recently (last seen 2026-07-18 09:41:00Z)
  ```

  That note gets appended to the Claude prompt, so the diagnosis can say
  "this is the third time" instead of treating every failure as novel.

### Running it

No PAT or Claude key needed to see storage working - just:

```powershell
dotnet build
dotnet run --project src/AiEngineeringSensor.Api
```

A `ai-engineering-sensor.db` SQLite file appears in the `AiEngineeringSensor.Api`
working directory on first run (gitignored). Send a couple of test events:

```powershell
./tools/send-test-webhook.ps1
./tools/send-test-workflow-run.ps1
curl "http://localhost:5080/observations/repeated-failures?repository=dao/example-repo"
```

Note: with the default fake IDs, `send-test-workflow-run.ps1` cannot
actually populate `repeated-failures` on its own — the fake `RunId` makes
`GetRunJobsAsync` return 404, so no failing test names ever reach the
store. To see the panel populate, point `-Owner`/`-Repo`/`-RunId` at a
real workflow run with real failing tests that your `GitHub:ApiToken` can
read, and run it twice.

To point at Postgres instead of SQLite later: add
`Microsoft.EntityFrameworkCore.Npgsql` to `AiEngineeringSensor.Data`, change
`options.UseSqlite(...)` to `options.UseNpgsql(...)` in `Program.cs`, and
update the `ConnectionStrings:Sensor` value. `ObservationDbContext` and
`SqliteObservationStore` don't need to change - only the provider call.

Want to inspect the data directly? Any SQLite browser (e.g. "DB Browser for
SQLite") or the `sqlite3` CLI can open `ai-engineering-sensor.db` - it's one
table, `Observations`.

## Day 5: PR comments + dashboard

The last piece from the original plan. Two additions:

### PR comments

`IActionDispatcher` (in `Core`) is called right after a diagnosis is attached.
`GitHubPrCommentDispatcher` formats it as Markdown and posts it via
`POST /repos/{owner}/{repo}/issues/{pr_number}/comments` (PRs are issues under
the hood on GitHub). It skips silently - with a log line, not an error - when
there's no matching PR or no diagnosis yet, same posture as every other stage.

**Your `GitHub:ApiToken` needs broader scope now.** Day 2 only needed
`actions:read`. Posting comments needs `pull_requests:write` too
(fine-grained), or just `repo` (classic, which already covers both). Update
whatever token you generated in Day 2 rather than making a new one, and make
sure "Pull requests" is included in your webhook's event list from Day 1.

The comment itself looks like:

```
### 🤖 AI Engineering Sensor

Build **failure** — Passed: 40, Failed: 2, Skipped: 0 | Failing: OrderServiceTests.Should_Throw_When_Repository_Null, OrderServiceTests.Should_Return_NotFound_When_Order_Missing

<Claude's diagnosis text>

<details><summary>Repeated failure history</summary>

Repeated failures - these tests have failed before, not just in this build:
- OrderServiceTests.Should_Throw_When_Repository_Null: failed 3 times recently (last seen ...)

</details>
```

Testing this for real requires an actual PR you own with a workflow that
fails and a token with write access - `send-test-workflow-run.ps1`'s fake
repo will fail at this final step too (caught and logged, not thrown), same
as it does for the jobs-API call in Day 2.

**Known behavior: every failing workflow triggers Claude.** The sensor
doesn't distinguish between test workflows and metadata workflows (e.g. a
"PR Lint" job that checks conventional-commit titles). If a repo has a
lint-only workflow that fails on your PR title, you'll get a bot comment
about that too — with `passed=0, failed=0` because there were no tests to
scrape. A workflow-name allowlist (e.g. only diagnose runs whose
`workflow_run.name` matches a configured pattern like `^CI$`) is the
obvious next step and would live in `GitHubActionsEventHandler.cs`
alongside the existing `action == "completed"` filter.

### Dashboard

Open `http://localhost:5080/` while the API is running. It's a single static
`wwwroot/index.html` - no build step, no framework - that polls
`/observations/recent` and `/observations/repeated-failures` every 10 seconds:

- A table of recent observations: repo, PR, build status badge, test summary,
  AI diagnosis, and a 🔁 flag when `RepeatedFailuresNote` is set.
- A repository lookup box for the repeated-failures panel.

It's deliberately thin - no auth, no charts, no history-over-time view. Good
enough to *see* the pipeline working end to end; a real dashboard (auth,
trends, filtering) is out of scope for this project's original 5-day plan.

## Running via Docker

```powershell
cp .env.example .env
# fill in .env with your real GitHub:ApiToken / WebhookSecret / Claude key

docker compose up --build
```

The API listens on `http://localhost:8080` this way (not 5080 - that's the
`dotnet run` port from `launchSettings.json`, unrelated to the container's
port mapping). The SQLite file lives in a named Docker volume
(`sensor-data`), so `docker compose down` doesn't lose your history -
`docker compose down -v` would.

`Dockerfile` is a multi-stage build: only the `Api` project (and what it
references - `Core`, `GitHub`, `Ai`, `Data`) gets published into the runtime
image. The sandbox tools and test project stay out of it, since they're dev
utilities, not something that needs to run in production.

## CI/CD

`.github/workflows/ci.yml` runs on every push and PR to `main`:

1. **build-and-test** - restores, builds in Release, runs the
   `AiEngineeringSensor.Tests` project (xUnit), publishes the `.trx` results
   as a workflow artifact.
2. **docker-build** - builds the `Dockerfile` image (build-only, no push) as
   a smoke test that the container still builds cleanly.

What's tested and why: the test project deliberately targets the *pure
logic* pieces - `DotnetTestLogParser` (the most fragile piece in the whole
pipeline, per Day 2's known-limitation note), `RepeatedFailureAnalyzer`,
`GitHubEventMapper`, and `GitHubWebhookValidator`'s signature check. Nothing
that needs a live network call (GitHub API, Claude API) is unit-tested here -
that's what the `ParserSandbox` / `DiagnosisSandbox` console tools are for,
run manually against real credentials.

**This is CI, not CD** - there's no deploy step, because there's no target
environment configured yet. To turn this into CD once you pick one:

- **AWS** (ECR + ECS / App Runner / Elastic Beanstalk): add a step after
  `docker-build` that logs into ECR (`aws-actions/amazon-ecr-login`), tags
  and pushes the image, then triggers a deployment (new ECS task definition,
  App Runner update, or `eb deploy`). Needs AWS credentials as repo secrets
  (`AWS_ACCESS_KEY_ID` / `AWS_SECRET_ACCESS_KEY`, or better, OIDC federation
  so no long-lived keys are stored in GitHub at all).
- **Azure Container Apps**: `azure/login` + `az containerapp update`.
- **Fly.io / Render**: usually just their CLI + an API token secret - the
  simplest option if you want a deploy step without standing up cloud infra
  first.

None of these are implemented here since picking one is a real architectural
decision, not something to default into silently.

## What's next (V2+, not built)

Per the original plan, deliberately left for later:
- Multi-agent collaboration
- Long-term vector memory
- Autonomous code fixing (opening a PR with a suggested patch, not just a comment)
- Kubernetes deployment
- More connectors (GitLab, Azure DevOps, Jira, Datadog, Slack)
- Complex planning algorithms
- Real auth + multi-tenant support if this becomes a shared platform

## Roadmap - complete

| Day | Adds |
|---|---|
| 1 ✅ | Solution, Agent Orchestrator seam, GitHub webhook → Observation |
| 2 ✅ | Connect to GitHub Actions, parse build/test logs into the Observation |
| 3 ✅ | Feed Observation to Claude, populate `Observation.AiDiagnosis` |
| 4 ✅ | SQLite via EF Core, detect repeated failures, feed them into the prompt |
| 5 ✅ | Post the diagnosis as a PR comment, minimal live dashboard |

That's the full "GitHub PR → build finished → test results → observation →
AI analyzes → comment on PR" loop from the original plan, running as a real
(if small) multi-project .NET solution.
