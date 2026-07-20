<#
.SYNOPSIS
    Sends a simulated GitHub "pull_request" webhook to your locally running
    AiEngineeringSensor.Api, correctly signed with HMAC-SHA256, so you can
    verify Day 1 works end to end without needing ngrok or a real GitHub repo.

.EXAMPLE
    ./tools/send-test-webhook.ps1
#>

param(
    [string]$Url = "http://localhost:5080/webhooks/github",
    [string]$Secret = "dev-secret-change-me"
)

$payload = @'
{
  "action": "opened",
  "number": 42,
  "pull_request": {
    "title": "Fix null reference in OrderService",
    "html_url": "https://github.com/dao/example-repo/pull/42",
    "head": { "ref": "fix/order-null-ref", "sha": "abc1234" },
    "base": { "ref": "main" }
  },
  "repository": { "full_name": "dao/example-repo" },
  "sender": { "login": "dao" }
}
'@

$hmac = New-Object System.Security.Cryptography.HMACSHA256
$hmac.Key = [System.Text.Encoding]::UTF8.GetBytes($Secret)
$hashBytes = $hmac.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($payload))
$signature = "sha256=" + (($hashBytes | ForEach-Object { $_.ToString("x2") }) -join "")

Write-Host "POST $Url" -ForegroundColor Cyan
Write-Host "Signature: $signature" -ForegroundColor DarkGray

$response = Invoke-RestMethod -Uri $Url -Method Post `
    -Headers @{
        "X-GitHub-Event"        = "pull_request"
        "X-Hub-Signature-256"   = $signature
    } `
    -ContentType "application/json" `
    -Body $payload

$response | ConvertTo-Json
