# admin-screenshots.ps1  -  Week 6 Part B: takes the Admin panel screenshots (docs\week6\b-*.png) with Playwright.
#
#   powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -TokenMinutes 2     # first: API + Admin running
#   powershell -ExecutionPolicy Bypass -File .\scripts\admin-screenshots.ps1
#
# Needs Node.js (LTS, https://nodejs.org). The first run installs Playwright into scripts\admin-screenshots\node_modules
# (git-ignored). It drives the Microsoft Edge that Windows already has, headless; nothing is clicked on your screen.
# It signs in with the fictional accounts admin and courier007 and creates (then deletes) one fictional shipment.
# Result: the b-*.png files and docs\week6\b-playwright-run.txt (one line per step, OK or FAILED with the reason).
param(
    [string]$AdminUrl = 'https://localhost:7341',
    [string]$DemoPassword = $env:APEXPOST_DEMO_PASSWORD,
    [int]$TokenMinutes = 0
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$tool = Join-Path $PSScriptRoot 'admin-screenshots'

if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
    throw "Node.js was not found. Install the LTS version from https://nodejs.org, open a new PowerShell window and run this again."
}

if (-not $DemoPassword) {
    $line = & dotnet user-secrets list --project (Join-Path $root 'ApexPost.Api') | Where-Object { $_ -like 'Auth:DemoPassword = *' } | Select-Object -First 1
    if ($line) { $DemoPassword = $line.Substring('Auth:DemoPassword = '.Length) }
}
if (-not $DemoPassword) { throw "No demo password in user-secrets. Run .\scripts\set-dev-secrets.ps1 once." }

# The token lifetime the API was started with (week6-run.ps1 writes it); 15 minutes if unknown.
if ($TokenMinutes -le 0) {
    $saved = Join-Path $env:TEMP 'apexpost-week6-run.tokenminutes'
    $TokenMinutes = 15
    if (Test-Path $saved) { $TokenMinutes = [int](Get-Content $saved -Raw).Trim() }
}

$code = & curl.exe -k -s -o NUL -w "%{http_code}" --max-time 5 "$AdminUrl/login"
if ("$code" -eq '000') { throw "The Admin panel does not answer at $AdminUrl. Start it first: .\scripts\week6-run.ps1" }

Push-Location $tool
try {
    if (-not (Test-Path (Join-Path $tool 'node_modules\playwright'))) {
        Write-Host "First run: npm install (Playwright library only, no browser download)..." -ForegroundColor Cyan
        & npm install --no-audit --no-fund
        if ($LASTEXITCODE -ne 0) { throw "npm install failed." }
    }

    $env:APEXPOST_DEMO_PASSWORD = $DemoPassword
    $env:ADMIN_URL = $AdminUrl
    $env:TOKEN_MINUTES = "$TokenMinutes"
    & node take-screenshots.mjs
    $exit = $LASTEXITCODE
} finally {
    Remove-Item Env:\APEXPOST_DEMO_PASSWORD -ErrorAction SilentlyContinue
    Pop-Location
}

if ($exit -eq 0) { Write-Host "All steps passed. Screenshots: docs\week6\b-*.png" -ForegroundColor Green }
else { Write-Host "Some steps failed: see docs\week6\b-playwright-run.txt and scripts\admin-screenshots\failed\*.png" -ForegroundColor Yellow }
