# week6-run.ps1  -  starts everything for the Week 6 screenshots (A5 observability, Part B admin panel) and sends demo traffic.
#
#   powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1                    # dashboard + API + Admin + Web + traffic
#   powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -TokenMinutes 2    # short tokens: shows the session expiry
#   powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -TrafficOnly       # apps already running: traffic again
#   powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -Stop              # closes the windows this script opened
#
# What it does:
#   1. Aspire dashboard in Docker (UI http://localhost:18888, OTLP gRPC on localhost:4317), bound to 127.0.0.1 only.
#   2. dotnet build once, then API (https://localhost:7241), Admin (https://localhost:7341) and Web (https://localhost:7141),
#      each in its own window, so their console logs can be photographed.
#   3. Demo traffic through the API: sign-ins, a new shipment, status changes, scan uploads (custom span and metrics), the
#      usual errors (400, 401, 403, 404, 409) and one request with a FIXED traceparent, so the trace can be found by its id.
#   4. Prints where each A5 screenshot is.
# Needs: .NET 10 SDK, SQL Server LocalDB, Docker Desktop (only for the dashboard), scripts\set-dev-secrets.ps1 run once.
# Only fictional data is sent. Nothing is written into the repository except the apps' own logs\ folders (git-ignored).
param(
    [int]$TokenMinutes = 15,
    [switch]$SkipBuild,
    [switch]$NoWeb,
    [switch]$NoDashboard,
    [switch]$TrafficOnly,
    [switch]$Stop,
    [string]$DemoPassword = $env:APEXPOST_DEMO_PASSWORD
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $root
$pidFile = Join-Path $env:TEMP 'apexpost-week6-run.pids'
$apiBase = 'https://localhost:7241'
$adminBase = 'https://localhost:7341'
$webBase = 'https://localhost:7141'
$fixedTraceId = '0af7651916cd43dd8448eb211c80319c'
$fixedTraceparent = "00-$fixedTraceId-b7ad6b7169203331-01"

function Write-Step([string]$text) { Write-Host ""; Write-Host "== $text" -ForegroundColor Cyan }

function Stop-Started {
    $ErrorActionPreference = 'Continue'
    if (-not (Test-Path $pidFile)) { Write-Host "Nothing to stop ($pidFile does not exist)."; return }
    foreach ($id in Get-Content $pidFile) {
        if ($id -match '^\d+$') { & taskkill.exe /PID $id /T /F 2>&1 | Out-Null }
    }
    Remove-Item $pidFile -Force
    Write-Host "Closed the API, Admin and Web windows this script had opened. The dashboard container keeps running (docker stop aspire-dashboard)."
}

if ($Stop) { Stop-Started; return }

if ($TokenMinutes -lt 1 -or $TokenMinutes -gt 60) { throw "-TokenMinutes must be between 1 and 60." }

function Get-Status([string]$url) {
    $code = & curl.exe -k -s -o NUL -w "%{http_code}" --max-time 5 $url
    return "$code"
}

function Wait-Up([string]$name, [string]$url, [int]$seconds = 240) {
    $deadline = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $deadline) {
        $code = Get-Status $url
        if ($code -ne '000' -and $code -ne '') {
            Write-Host ("  {0,-6} is up: {1} answered HTTP {2}" -f $name, $url, $code) -ForegroundColor Green
            return
        }
        Start-Sleep -Seconds 2
    }
    throw "$name did not answer at $url within $seconds seconds. Read the error in its window."
}

function Start-Dashboard {
    $ErrorActionPreference = 'Continue'
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        Write-Host "  Docker was not found: the apps run without the dashboard (logs still go to the console and logs\*.json)." -ForegroundColor Yellow
        return
    }
    $existing = & docker ps -a --filter 'name=^aspire-dashboard$' --format '{{.Names}}' 2>$null
    if ($existing -eq 'aspire-dashboard') {
        & docker start aspire-dashboard 2>&1 | Out-Null
        Write-Host "  Started the existing container aspire-dashboard."
        $login = & docker logs aspire-dashboard 2>&1 | Select-String 'login\?t=' | Select-Object -Last 1
        if ($login) { Write-Host "  It asks for a login token; open the link from its log: $($login.Line.Trim())" -ForegroundColor Yellow }
    } else {
        # Local demo only: published on 127.0.0.1, so the unsecured UI cannot be reached from another machine.
        & docker run -d --name aspire-dashboard `
            -p 127.0.0.1:18888:18888 -p 127.0.0.1:4317:18889 `
            -e DASHBOARD__FRONTEND__AUTHMODE=Unsecured `
            -e ASPIRE_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true `
            -e DOTNET_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true `
            mcr.microsoft.com/dotnet/aspire-dashboard:latest 2>&1 | Out-Null
        Write-Host "  Created the container aspire-dashboard (first time: the image download takes a minute)."
    }
    $state = & docker ps --filter 'name=^aspire-dashboard$' --format '{{.Status}}' 2>$null
    if ($state) { Write-Host "  Dashboard: http://localhost:18888   ($state)" -ForegroundColor Green }
    else { Write-Host "  The dashboard container is not running. Is Docker Desktop started? (docker logs aspire-dashboard)" -ForegroundColor Yellow }
}

function Start-App([string]$title, [string]$project, [string]$environment) {
    $command = "`$host.UI.RawUI.WindowTitle = '$title'; $environment dotnet run --no-build --project $project --launch-profile https"
    $process = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoExit', '-NoProfile', '-Command', $command) `
        -WorkingDirectory $root -PassThru
    Add-Content -Path $pidFile -Value $process.Id
}

# ---------------------------------------------------------------- 1-2. dashboard and apps
if (-not $TrafficOnly) {
    if (Test-Path $pidFile) { Write-Step "Closing the windows of the previous run"; Stop-Started }

    if (-not $NoDashboard) { Write-Step "1/4 Aspire dashboard"; Start-Dashboard }

    if (-not $SkipBuild) {
        Write-Step "2/4 dotnet build (once, so the three apps do not build the same projects at the same time)"
        & dotnet build ApexPost.slnx -nodeReuse:false
        if ($LASTEXITCODE -ne 0) { throw "The build failed; fix it first (see the errors above)." }
    }

    Write-Step "2/4 starting the apps (token lifetime $TokenMinutes min)"
    Set-Content -Path (Join-Path $env:TEMP 'apexpost-week6-run.tokenminutes') -Value $TokenMinutes   # read by admin-screenshots.ps1
    Start-App 'ApexPost API'   'ApexPost.Api'   "`$env:Auth__Jwt__LifetimeMinutes = '$TokenMinutes';"
    Wait-Up 'API' "$apiBase/api/v2/shipments"
    Start-App 'ApexPost Admin' 'ApexPost.Admin' ''
    if (-not $NoWeb) { Start-App 'ApexPost Web' 'ApexPost.Web' '' }
    Wait-Up 'Admin' "$adminBase/login"
    if (-not $NoWeb) { Wait-Up 'Web' "$webBase/health" }
}

# ---------------------------------------------------------------- 3. demo traffic
Write-Step "3/4 demo traffic through the API"

$project = Join-Path $root 'ApexPost.Api'
function Get-DevSecret([string]$name) {
    $line = & dotnet user-secrets list --project $project | Where-Object { $_ -like "$name = *" } | Select-Object -First 1
    if ($line) { return $line.Substring($name.Length + 3) }
    return $null
}
if (-not $DemoPassword) { $DemoPassword = Get-DevSecret 'Auth:DemoPassword' }
$partnerKey = Get-DevSecret 'Partner:ApiKey'
if (-not $DemoPassword) { throw "No demo password in user-secrets. Run .\scripts\set-dev-secrets.ps1 once." }

$tmp = Join-Path $env:TEMP 'apexpost-week6-run'
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
$results = New-Object System.Collections.Generic.List[object]

function Send([string]$name, [string]$expected, [string]$method, [string]$path, [string]$token = '', [string]$json = '', [string]$traceparent = '', [string]$apiKey = '') {
    $curlArgs = @('-k', '-s', '--max-time', '30', '-D', "$tmp\headers.txt", '-o', "$tmp\last.json", '-w', '%{http_code}', '-X', $method, "$apiBase$path")
    if ($token) { $curlArgs += @('-H', "Authorization: Bearer $token") }
    if ($apiKey) { $curlArgs += @('-H', "X-Api-Key: $apiKey") }
    if ($traceparent) { $curlArgs += @('-H', "traceparent: $traceparent") }
    if ($json) {
        Set-Content -Path "$tmp\body.json" -Value $json -Encoding UTF8 -NoNewline
        $curlArgs += @('-H', 'Content-Type: application/json', '--data-binary', "@$tmp\body.json")
    }
    if (Test-Path "$tmp\headers.txt") { Remove-Item "$tmp\headers.txt" -Force }
    $actual = & curl.exe @curlArgs
    $correlation = $null
    if (Test-Path "$tmp\headers.txt") {
        # HTTP/2 sends lower-case header names; -like ignores case.
        $correlation = Get-Content "$tmp\headers.txt" | Where-Object { $_ -like 'X-Correlation-Id:*' } | Select-Object -First 1
        if ($correlation) { $correlation = $correlation.Substring(17).Trim() }
    }
    $results.Add([pscustomobject]@{ Case = $name; Expected = $expected; Actual = "$actual"; Ok = ("$actual" -eq $expected); CorrelationId = $correlation })
}

function Get-Token([string]$user) {
    $body = @{ userName = $user; password = $DemoPassword } | ConvertTo-Json
    Set-Content -Path "$tmp\login.json" -Value $body -Encoding UTF8 -NoNewline
    $text = & curl.exe -k -s --max-time 30 -X POST "$apiBase/api/v2/auth/token" -H 'Content-Type: application/json' --data-binary "@$tmp\login.json"
    $token = ($text | ConvertFrom-Json).accessToken
    if (-not $token) { throw "Sign-in as $user failed: $text (no answer within 30 s? A console window in 'Select' mode pauses its app: press Esc in it.)" }
    return $token
}

$admin = Get-Token 'admin'
$courier7 = Get-Token 'courier007'
$courier8 = Get-Token 'courier008'

$tracking = 'APX-' + (Get-Random -Minimum 20000000 -Maximum 29999999)
$parcel = @{ trackingNumber = $tracking; weightKg = 4.2; recipientName = 'Ishaan Mehra'; recipientPhone = '+44 20 7946 0102';
             recipientAddress = '21 Canal Street'; recipientCity = 'Northvale' } | ConvertTo-Json
function Scans([string]$courier, [int]$count) {
    $items = @()
    for ($i = 1; $i -le $count; $i++) {
        $items += @{ scanId = 'scan::' + [guid]::NewGuid(); scanType = 'InTransit'; location = "Northvale depot bay $i";
                     scannedAtUtc = (Get-Date).ToUniversalTime().AddMinutes(-10 * $i).ToString('o') }
    }
    return (@{ courierId = $courier; scans = $items } | ConvertTo-Json -Depth 5)
}

Send 'read with a fixed traceparent (A5 / B-17)' '200' 'GET'   '/api/v2/shipments/APX-10000004' -token $admin -traceparent $fixedTraceparent
Send 'list, page 1'                             '200' 'GET'   '/api/v2/shipments?page=1&pageSize=10' -token $admin
Send 'list, filter by city'                     '200' 'GET'   '/api/v2/shipments?city=Northvale' -token $admin
Send 'create (log event 4003, name/phone masked)' '201' 'POST'  '/api/v2/shipments' -token $admin -json $parcel
Send 'status PickedUp'                          '200' 'PATCH' "/api/v2/shipments/$tracking/status" -token $admin -json '{"status":"PickedUp"}'
Send 'courier007 uploads 3 scans (span + metrics)' '200' 'POST' "/api/v2/shipments/$tracking/scans" -token $courier7 -json (Scans 'courier-007' 3)
Send 'courier007 uploads 5 scans'               '200' 'POST'  "/api/v2/shipments/$tracking/scans" -token $courier7 -json (Scans 'courier-007' 5)
Send 'courier008 reads the scan history'        '200' 'GET'   "/api/v2/shipments/$tracking/scans" -token $courier8
# The InTransit scans above already moved the shipment from PickedUp to InTransit (ParcelTransitions.StatusAfterScan).
Send '409: status skips steps (InTransit -> Delivered)' '409' 'PATCH' "/api/v2/shipments/$tracking/status" -token $admin -json '{"status":"Delivered"}'
Send 'status OutForDelivery'                    '200' 'PATCH' "/api/v2/shipments/$tracking/status" -token $admin -json '{"status":"OutForDelivery"}'
Send '404: unknown shipment'                    '404' 'GET'   '/api/v2/shipments/APX-99999999' -token $admin
Send '400: invalid shipment'                    '400' 'POST'  '/api/v2/shipments' -token $admin -json '{"trackingNumber":"BAD-1","weightKg":99,"recipientName":"","recipientPhone":"abc","recipientAddress":"x","recipientCity":"y"}'
Send '403: courier may not create'              '403' 'POST'  '/api/v2/shipments' -token $courier7 -json $parcel
Send '403: upload for another courier'          '403' 'POST'  "/api/v2/shipments/$tracking/scans" -token $courier7 -json (Scans 'courier-008' 1)
Send '401: no token'                            '401' 'GET'   '/api/v2/shipments'
Send '401: wrong password (never logged)'       '401' 'POST'  '/api/v2/auth/token' -json '{"userName":"admin","password":"not-the-password"}'
if ($partnerKey) {
    Send 'partner route with the API key (key masked in logs)' '200' 'GET' "/api/v2/partner/shipments/$tracking" -apiKey $partnerKey
}

$results | Format-Table Case, Expected, Actual, Ok, CorrelationId -AutoSize
$failed = @($results | Where-Object { -not $_.Ok }).Count
if ($failed -eq 0) { Write-Host "All $($results.Count) requests answered as expected." -ForegroundColor Green }
else { Write-Host "$failed request(s) did not answer as expected (see the table)." -ForegroundColor Red }
$first = $results[0]
Write-Host ""
Write-Host "Fixed traceparent sent : $fixedTraceparent"
Write-Host "X-Correlation-Id back  : $($first.CorrelationId)   (must be the trace id $fixedTraceId)"
Write-Host "New shipment           : $tracking"

# ---------------------------------------------------------------- 4. where the screenshots are
Write-Step "4/4 A5 screenshots (save them in docs\week6\)"
$today = (Get-Date).ToString('yyyyMMdd')
@(
    "a5-01-console-log.png        the 'ApexPost API' window: structured lines with trace=..., CorrelationId, CourierId, UserRole",
    "a5-02-log-file.png           ApexPost.Api\logs\apexpost-api-$today.json in Notepad/VS Code: one JSON object per line;",
    "                             Ctrl+F 'created for': event 4003 shows *** for RecipientName and RecipientPhone, the city in clear",
    "a5-03-dashboard-logs.png     http://localhost:18888 > Structured logs > filter Application = apexpost-api",
    "a5-04-trace-by-id.png        Traces > search $fixedTraceId (the request sent with the fixed traceparent)",
    "a5-05-trace-admin-api-sql.png  open a shipment in the Admin panel ($adminBase), then Traces > newest apexpost-admin trace:",
    "                             ApexPost.Admin.GetShipment > HTTP GET > API request > SQL spans",
    "a5-06-trace-upload-span.png  Traces > POST api/v{version}/shipments/{trackingNumber}/scans > span ApexPost.UploadScans and its tags",
    "a5-07-metrics.png            Metrics > apexpost-api > apexpost.scans.uploaded (and apexpost.scans.per_batch)",
    "a5-08-correlation-id.png     this window: the table above, X-Correlation-Id = trace id"
) | ForEach-Object { Write-Host "  $_" }
Write-Host ""
Write-Host "Admin panel screenshots (Part B): powershell -ExecutionPolicy Bypass -File .\scripts\admin-screenshots.ps1"
Write-Host "Stop everything afterwards      : powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -Stop"
