# week7-8-start-api.ps1  -  starts the ApexPost API for the Week 7-8 Branch App (ApexPost.Branch).
#
#   powershell -ExecutionPolicy Bypass -File .\scripts\week7-8-start-api.ps1                   # Windows app: https://localhost:7241
#   powershell -ExecutionPolicy Bypass -File .\scripts\week7-8-start-api.ps1 -Http             # Android emulator: http://localhost:5241
#   powershell -ExecutionPolicy Bypass -File .\scripts\week7-8-start-api.ps1 -TokenMinutes 1   # short token: "Session expired" demo
#
# Why two modes:
#   - The Windows app runs on this PC and trusts the ASP.NET Core development certificate, so it calls https://localhost:7241
#     (the API's normal "https" launch profile).
#   - The Android emulator reaches this PC through 10.0.2.2 and does NOT trust that certificate. It calls http://10.0.2.2:5241.
#     The "https" profile also listens on http://localhost:5241, but the API redirects every http request to https
#     (app.UseHttpsRedirection), which the emulator cannot follow. With -Http the API listens on its http URL ONLY, so the
#     redirect middleware finds no https port and does not redirect. This is for Development only (the environment is forced
#     to Development below), and only a Debug build of the app allows plain HTTP, and only to 10.0.2.2.
#   Stop the API with Ctrl+C before switching modes: both modes use port 5241.
#
# The API itself is not changed. Needs: .NET 10 SDK, SQL Server LocalDB, scripts\set-dev-secrets.ps1 run once.
param(
    [switch]$Http,
    [int]$TokenMinutes = 15
)

$ErrorActionPreference = 'Stop'
if ($TokenMinutes -lt 1 -or $TokenMinutes -gt 60) { throw "-TokenMinutes must be between 1 and 60." }

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'ApexPost.Api'

# Only for this window: the token lifetime (appsettings Auth:Jwt:LifetimeMinutes) and the environment.
$env:Auth__Jwt__LifetimeMinutes = "$TokenMinutes"

if ($Http) {
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    Write-Host "ApexPost API, HTTP only (Development), token lifetime $TokenMinutes min" -ForegroundColor Cyan
    Write-Host "  API on this PC:          http://localhost:5241/"
    Write-Host "  Android emulator calls:  http://10.0.2.2:5241/   (ApexPost.Branch, Debug build)"
    Write-Host "  Stop with Ctrl+C." -ForegroundColor DarkGray
    & dotnet run --project $project --no-launch-profile --urls 'http://localhost:5241'
}
else {
    Write-Host "ApexPost API, launch profile https, token lifetime $TokenMinutes min" -ForegroundColor Cyan
    Write-Host "  Windows app calls:       https://localhost:7241/"
    Write-Host "  Swagger:                 https://localhost:7241/swagger"
    Write-Host "  Stop with Ctrl+C." -ForegroundColor DarkGray
    & dotnet run --project $project --launch-profile https
}
