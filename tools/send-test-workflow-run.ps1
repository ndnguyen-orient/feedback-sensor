<#
.SYNOPSIS
    Sends a simulated GitHub "workflow_run" (completed) webhook to your locally
    running AiEngineeringSensor.Api.

.DESCRIPTION
    With fake owner/repo/run values (the defaults), the API will still accept
    the webhook, but GitHubActionsClient's call to the real GitHub REST API
    for job details will fail - HandleWorkflowRunEventAsync catches that and
    returns just the top-level conclusion, so you'll see a build result with
    conclusion=failure but passed=0, failed=0. That's expected and shows the
    graceful-degradation path working.

    To see real parsed test counts, point -Owner/-Repo/-RunId at a workflow
    run that actually exists in a repo your GitHub:ApiToken can read, and run
    this against an environment where that token is configured.

.EXAMPLE
    ./tools/send-test-workflow-run.ps1
    ./tools/send-test-workflow-run.ps1 -Owner dao -Repo example-repo -RunId 123456789
#>

param(
    [string]$Url = "http://localhost:5080/webhooks/github",
    [string]$Secret = "dev-secret-change-me",
    [string]$Owner = "dao",
    [string]$Repo = "example-repo",
    [long]$RunId = 999999999,
    [string]$HeadSha = "abc1234"
)

$payload = @"
{
  "action": "completed",
  "workflow_run": {
    "id": $RunId,
    "name": "CI",
    "head_sha": "$HeadSha",
    "conclusion": "failure",
    "status": "completed",
    "html_url": "https://github.com/$Owner/$Repo/actions/runs/$RunId",
    "updated_at": "$(([DateTime]::UtcNow).ToString("o"))"
  },
  "repository": { "full_name": "$Owner/$Repo" }
}
"@

$hmac = New-Object System.Security.Cryptography.HMACSHA256
$hmac.Key = [System.Text.Encoding]::UTF8.GetBytes($Secret)
$hashBytes = $hmac.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($payload))
$signature = "sha256=" + (($hashBytes | ForEach-Object { $_.ToString("x2") }) -join "")

Write-Host "POST $Url (workflow_run, head_sha=$HeadSha)" -ForegroundColor Cyan

$response = Invoke-RestMethod -Uri $Url -Method Post `
    -Headers @{
        "X-GitHub-Event"      = "workflow_run"
        "X-Hub-Signature-256" = $signature
    } `
    -ContentType "application/json" `
    -Body $payload

$response | ConvertTo-Json
