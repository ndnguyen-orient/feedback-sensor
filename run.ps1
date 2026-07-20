<#
.SYNOPSIS
    One-shot local dev startup: checks prerequisites, builds, and runs the API.

.DESCRIPTION
    Doesn't create or manage secrets for you - it just checks whether
    appsettings.Development.json looks configured and warns (without blocking)
    if something's still empty, since not every workflow needs every key
    (e.g. testing storage alone needs none of them). Then builds and runs
    the API project.

.EXAMPLE
    ./run.ps1
#>

$ErrorActionPreference = "Stop"

Write-Host "== AI Engineering Sensor - quick start ==" -ForegroundColor Cyan

# 1. Check the .NET SDK is present
try {
    $dotnetVersion = dotnet --version
    Write-Host "Using .NET SDK $dotnetVersion" -ForegroundColor DarkGray
}
catch {
    Write-Host "dotnet SDK not found on PATH. Install .NET 8 SDK: https://dotnet.microsoft.com/download" -ForegroundColor Red
    exit 1
}

# 2. Sanity-check secrets (warn, don't block)
$devSettingsPath = "src/AiEngineeringSensor.Api/appsettings.Development.json"

if (Test-Path $devSettingsPath) {
    $devSettings = Get-Content $devSettingsPath -Raw | ConvertFrom-Json

    if ([string]::IsNullOrWhiteSpace($devSettings.GitHub.ApiToken)) {
        Write-Host "GitHub:ApiToken is empty - GitHub Actions log fetching and PR comments will be skipped (logged as warnings, not errors)." -ForegroundColor Yellow
    }
    if ([string]::IsNullOrWhiteSpace($devSettings.Claude.ApiKey)) {
        Write-Host "Claude:ApiKey is empty - AI diagnosis will be skipped (build results still get stored)." -ForegroundColor Yellow
    }
    if ($devSettings.GitHub.WebhookSecret -eq "dev-secret-change-me") {
        Write-Host "GitHub:WebhookSecret is still the placeholder - fine for tools/send-test-webhook.ps1, but change it before pointing a real GitHub webhook here." -ForegroundColor Yellow
    }
}
else {
    Write-Host "$devSettingsPath not found - falling back to appsettings.json defaults only." -ForegroundColor Yellow
}

# 3. Build
Write-Host "`nRestoring and building..." -ForegroundColor Cyan
dotnet restore
dotnet build --no-restore

# 4. Run
Write-Host "`nStarting the API - dashboard will be at http://localhost:5080/" -ForegroundColor Cyan
Write-Host "Press Ctrl+C to stop.`n" -ForegroundColor DarkGray

dotnet run --project src/AiEngineeringSensor.Api --no-build
