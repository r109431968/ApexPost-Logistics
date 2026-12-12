# debug-load.ps1  -  Week 6 (A4), branch week6-debug-demo only: sends load to the two debugging-demo endpoints of the API.
#
#   powershell -ExecutionPolicy Bypass -File .\scripts\debug-load.ps1 -Scenario export        # 10 manifest exports (investigation 2)
#   powershell -ExecutionPolicy Bypass -File .\scripts\debug-load.ps1 -Scenario leak          # 2 000 lookups (investigation 3)
#
# Start the API first (Visual Studio F5, or week6-run.ps1 -NoWeb). Only the local API is called, with fictional data.
param(
    [ValidateSet('export', 'leak')][string]$Scenario = 'export',
    [int]$Requests = 0,
    [string]$ApiBase = 'https://localhost:7241',
    [string]$DemoPassword = $env:APEXPOST_DEMO_PASSWORD
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$tmp = Join-Path $env:TEMP 'apexpost-debug-load'
New-Item -ItemType Directory -Force -Path $tmp | Out-Null

if (-not $DemoPassword) {
    $line = & dotnet user-secrets list --project (Join-Path $root 'ApexPost.Api') | Where-Object { $_ -like 'Auth:DemoPassword = *' } | Select-Object -First 1
    if ($line) { $DemoPassword = $line.Substring('Auth:DemoPassword = '.Length) }
}
if (-not $DemoPassword) { throw "No demo password in user-secrets. Run .\scripts\set-dev-secrets.ps1 once." }
Set-Content -Path "$tmp\login.json" -Value (@{ userName = 'admin'; password = $DemoPassword } | ConvertTo-Json) -Encoding UTF8 -NoNewline
$tokenText = & curl.exe -k -s -X POST "$ApiBase/api/v2/auth/token" -H 'Content-Type: application/json' --data-binary "@$tmp\login.json"
$token = ($tokenText | ConvertFrom-Json).accessToken
if (-not $token) { throw "Sign-in as admin failed (is the API running at $ApiBase?): $tokenText" }
$auth = "Authorization: Bearer $token"

function Get-ApiMemoryMB {
    $process = Get-Process -Name 'ApexPost.Api' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -eq $process) { return '?' }
    return [Math]::Round($process.WorkingSet64 / 1MB, 0)
}

if ($Scenario -eq 'export') {
    if ($Requests -le 0) { $Requests = 10 }
    Write-Host "Investigation 2: $Requests manifest exports of about 4 000 lines each (take a memory snapshot before and after)." -ForegroundColor Cyan
    for ($i = 1; $i -le $Requests; $i++) {
        $result = "$(& curl.exe -k -s -o "$tmp\manifest.csv" -w '%{http_code} %{time_total} %{size_download}' -H $auth "$ApiBase/api/v2/demo/manifest.csv?lines=4000")".Split(' ')
        Write-Host ("  export {0,2}: HTTP {1}, {2,8:N0} bytes, {3} s, API working set {4} MB" -f $i, $result[0], [int]$result[2], $result[1], (Get-ApiMemoryMB))
    }
    return
}

if ($Requests -le 0) { $Requests = 2000 }
$batch = 250
Write-Host "Investigation 3: $Requests shipment lookups in batches of $batch; memory should go up and never come back down." -ForegroundColor Cyan
Write-Host ("  start: API working set {0} MB" -f (Get-ApiMemoryMB))
$url = "$ApiBase/api/v2/demo/lookup/APX-10000004"
$sent = 0
while ($sent -lt $Requests) {
    $count = [Math]::Min($batch, $Requests - $sent)
    # One curl process per batch (curl -K reads the URL list from a file and reuses the connection): fast and quiet.
    $config = New-Object System.Collections.Generic.List[string]
    for ($i = 0; $i -lt $count; $i++) { $config.Add("url = `"$url`""); $config.Add('output = "NUL"') }
    $config | Set-Content -Path "$tmp\batch.txt" -Encoding ASCII
    & curl.exe -k -s -H $auth -K "$tmp\batch.txt"
    $sent += $count
    $answer = & curl.exe -k -s -H $auth $url
    $kept = ($answer | ConvertFrom-Json).snapshotsKept
    Write-Host ("  after {0,5} lookups: snapshots kept by the API {1,6}, API working set {2} MB" -f $sent, $kept, (Get-ApiMemoryMB))
}
Write-Host "Now capture and analyse a dump: powershell -ExecutionPolicy Bypass -File .\scripts\capture-dump.ps1" -ForegroundColor Cyan
