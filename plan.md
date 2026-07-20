# AI Engineering Sensor — Project Plan

## Vision

An agentic AI feedback loop for software engineering teams: a PR gets opened,
CI runs, and if something fails, an AI agent looks at what happened and
leaves a useful diagnosis directly on the PR — including whether this is a
new problem or one that keeps coming back.

The longer-term idea this MVP is a step toward: a standalone **AI Engineering
Feedback Platform** with a plugin architecture for integrations (GitHub,
GitLab, Azure DevOps, Jira, Datadog, ...), so new tools get added as
connectors and multiple projects can reuse the same platform. That end state
is *not* what gets built first — see "What this plan deliberately avoids"
below.

## Scope and estimates (as originally planned)

| Scope | Features | Time |
|---|---|---|
| MVP | GitHub + Build + Tests + AI summary | 5–7 days |
| V1 | + SonarQube, Jira, Slack, memory, planning | 2–3 weeks |
| Production-ready | Multi-agent, observability, plugin architecture, auth, deployment | 2–3 months |

This document tracks the **MVP**: a 5-day, evenings/weekend-sized build.
Each day was scoped to end in something demoable, not a partial slice of a
bigger feature.

## The core loop

```
GitHub PR
    │
    ▼
Build finished
    │
    ▼
Test results
    │
    ▼
Observation
    │
    ▼
AI analyzes
    │
    ▼
Comment on PR
```

Everything in the MVP exists to make this loop real, end to end, for one
connector (GitHub) and one CI system (GitHub Actions) before generalizing to
anything else.

## Day-by-day plan and status

### Day 1 — Foundation ✅
- Create the .NET solution
- Build the Agent Orchestrator (the seam every later day plugs into)
- Connect to a GitHub webhook, receive PR events
- **Delivered**: `AiEngineeringSensor.Core` (Observation model, orchestrator,
  in-memory store) + `AiEngineeringSensor.GitHub` (webhook signature
  validation, PR payload mapping) + `AiEngineeringSensor.Api` (the webhook
  endpoint).

### Day 2 — Build & test signal ✅
- Connect to GitHub Actions
- Parse build logs
- Parse test results
- Store observations
- **Delivered**: `GitHubActionsClient` (REST client for job logs),
  `DotnetTestLogParser` (regex-based `dotnet test` output parser),
  `GitHubActionsEventHandler` (ties it together into a `BuildResult`),
  correlated back to the Day 1 PR observation by repository + commit SHA.

### Day 3 — AI diagnosis ✅
- Connect an LLM (Claude)
- Feed observations to the agent
- Generate a diagnosis, e.g. *"Build failed because OrderServiceTests failed
  after the repository interface changed. Suggested fix..."*
- **Delivered**: `IAiDiagnosisService` abstraction in `Core`,
  `ClaudeDiagnosisService` in a new `AiEngineeringSensor.Ai` project calling
  the Anthropic Messages API. Only called on build failures, not green
  builds.

### Day 4 — Memory ✅
- Add memory (SQLite)
- Remember previous failures
- Show repeated issues
- **Delivered**: `AiEngineeringSensor.Data` (EF Core + SQLite implementation
  of `IObservationStore`, replacing the in-memory one), `Observation` gains
  `FailedTestNamesRaw`, `RepeatedFailureAnalyzer` aggregates recent failures
  per repository, and a repeated-failure note gets fed into the Claude
  prompt when a failing test has shown up before.

### Day 5 — Close the loop ✅
- Automatically comment on the GitHub PR
- Basic web dashboard
- **Delivered**: `IActionDispatcher` / `GitHubPrCommentDispatcher` posts the
  diagnosis (plus repeated-failure history) as a Markdown PR comment. A
  single-file `wwwroot/index.html` dashboard polls the existing API
  endpoints — recent observations table + repeated-failures lookup.

**At this point the full loop from the diagram above runs end to end**, as a
real (if small) multi-project .NET solution, not a prototype script.

## Architecture decisions and why

- **Connector-per-project, not per-event-type.** `AiEngineeringSensor.GitHub`
  handles both PR webhooks (Day 1) and Actions webhooks (Day 2) — it's still
  "GitHub." A future Jira or Slack connector would be its own project next to
  it. This is the plugin-architecture idea from the vision, sized down to
  "one connector" instead of built out prematurely for connectors that don't
  exist yet.
- **`Core` never references a connector.** `Observation`, `BuildResult`, the
  orchestrator, and the `IAiDiagnosisService` / `IActionDispatcher` /
  `IObservationStore` abstractions live in `Core` and know nothing about
  GitHub, Claude, or SQLite specifically. Each of those is a separate project
  implementing an interface, wired up with one DI registration in
  `Program.cs`. Swapping GitHub for GitLab, Claude for another model, or
  SQLite for Postgres is a registration change, not a rewrite.
- **Graceful degradation everywhere.** Missing API key, failed HTTP call, no
  matching PR for a build result — every one of these logs a warning and
  moves on rather than crashing the pipeline. A CI webhook firehose is not a
  place where one bad event should take down the whole receiver.
- **EnsureCreated over migrations, regex over structured logs, console
  scraping over CI-native test-result formats** — each of these is a
  deliberately cheaper choice than the "correct" long-term one, flagged in
  code comments at the point where it would need to change. The point of the
  MVP is the loop working, not each piece being production-grade in
  isolation.

## What this plan deliberately avoids (until proven necessary)

Per the original scoping, none of these are in the MVP:
- ❌ Multi-agent collaboration
- ❌ Long-term vector memory
- ❌ Autonomous code fixing (opening a PR with a patch, not just a comment)
- ❌ Kubernetes deployment
- ❌ Ten different integrations
- ❌ Complex planning algorithms
- ❌ Real auth / multi-tenancy (relevant only if this becomes a shared platform)

These are reasonable **V1 or later** features, not reasons to delay having
the core loop working.

## Suggested next steps, in rough priority order

1. **Get all 5 days compiling and running end to end** against a real repo -
   this hasn't been verified with an actual `dotnet build` yet (see README).
2. **Swap console-log scraping for structured test output** (`.trx` or JUnit
   XML via workflow artifacts) - the single most fragile piece from Day 2.
3. **Real EF Core migrations** instead of `EnsureCreated()` - the schema will
   change the moment a second field gets added.
4. **A second connector** (Jira for ticket creation, or Slack for
   notifications) - the first real test of whether the plugin boundary
   actually holds up, or whether `Core`'s abstractions need to flex.
5. Only after the above: revisit the V1/V2 list above.
