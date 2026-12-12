# vuln-demo-probe.ps1  -  Week 6 (A2), branch week6-vuln-demo only: checks whether each demo vulnerability is present and
# writes the evidence to docs\week6\a2-demo-<Label>.md. Run it on the vulnerable commit and again on the fixed one.
#
#   1) apps STOPPED (it builds):  powershell -ExecutionPolicy Bypass -File .\scripts\vuln-demo-probe.ps1 -Part static -Label vulnerable
#   2) API + Admin RUNNING:       powershell -ExecutionPolicy Bypass -File .\scripts\vuln-demo-probe.ps1 -Part live   -Label vulnerable
#
# static: a normal build of ApexPost.Infrastructure (warnings are errors -> EF1002), the Week 5 unit test for the random
#         Development signing key, and a code search for the four vulnerable patterns.
# live:   SQL injection through GET /api/v2/demo/tracking-numbers (row count and a WAITFOR timing), and a shipment whose
#         recipient name is HTML, to be opened in the Admin panel (stored XSS) - the script prints its address.
# Only the local API on localhost is attacked, with fictional data.
param(
    [ValidateSet('static', 'live')][string]$Part = 'static',
    [string]$Label = 'vulnerable',
    [string]$ApiBase = 'https://localhost:7241',
    [string]$AdminBase = 'https://localhost:7341',
    [string]$DemoPassword = $env:APEXPOST_DEMO_PASSWORD
)

$ErrorActionPreference = 'Stop'
if ($Label -notmatch '^[A-Za-z0-9._-]+$') { throw "Use only letters, digits, '.', '_' or '-' in -Label." }
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $root
$out = Join-Path $root "docs\week6\a2-demo-$Label.md"
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $out) | Out-Null
$commit = "$(& git rev-parse --short HEAD) ($(& git log -1 --format=%s))"
$md = New-Object System.Collections.Generic.List[string]

function Add-Block([string]$title, [string[]]$text) {
    $md.Add("### $title")
    $md.Add('')
    $md.Add('```text')
    if ($text.Count -eq 0) { $md.Add('(nothing)') } else { foreach ($line in $text) { $md.Add($line) } }
    $md.Add('```')
    $md.Add('')
}

if ($Part -eq 'static') {
    $md.Add("# A2 vulnerability demo: $Label")
    $md.Add('')
    $md.Add("Commit: $commit. Written by scripts/vuln-demo-probe.ps1 on $(Get-Date -Format 'yyyy-MM-dd HH:mm').")
    $md.Add('')
    $md.Add('## Static checks (no app running)')
    $md.Add('')

    # Native tools write warnings to stderr; Windows PowerShell must not turn them into terminating errors here.
    $ErrorActionPreference = 'Continue'

    Write-Host "1/3 normal build of ApexPost.Infrastructure (warnings are errors)..." -ForegroundColor Cyan
    $build = @(& dotnet build ApexPost.Infrastructure\ApexPost.Infrastructure.csproj --no-incremental -nodeReuse:false 2>&1 | ForEach-Object { "$_" })
    $buildExit = $LASTEXITCODE
    $ef = @($build | Where-Object { $_ -match 'EF1002' } | ForEach-Object { ($_ -replace '\s+\[[^\]]+\]$', '').Trim() } | Select-Object -Unique)
    $summary = @($build | Where-Object { $_ -match 'Build succeeded|Build FAILED|error\(s\)|Error\(s\)|Warning\(s\)' } | Select-Object -Unique)
    Add-Block "Build (exit code $buildExit): EF1002 lines" ($ef + $summary)

    Write-Host "2/3 unit test: Development without a configured key gets a random key..." -ForegroundColor Cyan
    $test = @(& dotnet test ApexPost.UnitTests\ApexPost.UnitTests.csproj -p:TreatWarningsAsErrors=false --filter "FullyQualifiedName~missing_signing_key" 2>&1 | ForEach-Object { "$_" })
    $testExit = $LASTEXITCODE
    $testLines = @($test | Where-Object { $_ -match '^\s*(Passed|Failed)\s|Assert\.|Total tests|Passed!|Failed!|test summary|succeeded:|failed:' } | Select-Object -First 15)
    Add-Block "Unit test In_Development_a_missing_signing_key_gives_a_random_key_for_this_run (exit code $testExit)" $testLines

    Write-Host "3/3 code search for the four vulnerable patterns..." -ForegroundColor Cyan
    $grep = @(& git grep -n -F -e '(MarkupString)' -e 'localStorage.setItem' -e 'Password=' -e 'SigningSecret' -e 'FromSqlRaw($' -- '*.cs' '*.razor' 2>&1 | ForEach-Object { "$_" })
    Add-Block "git grep -n -F -e '(MarkupString)' -e 'localStorage.setItem' -e 'Password=' -e 'SigningSecret' -e 'FromSqlRaw(`$' ($($grep.Count) hits)" $grep

    $ErrorActionPreference = 'Stop'
    $md | Set-Content -Path $out -Encoding UTF8
    Write-Host ""
    Write-Host "Build exit $buildExit, EF1002 lines $($ef.Count); unit test exit $testExit; code search hits $($grep.Count)." -ForegroundColor Green
    Write-Host "Written: $out"
    Write-Host "Next: build with -p:TreatWarningsAsErrors=false, start the API and the Admin panel, then run -Part live."
    return
}

# ---------------------------------------------------------------- live part
if (-not $DemoPassword) {
    $line = & dotnet user-secrets list --project (Join-Path $root 'ApexPost.Api') | Where-Object { $_ -like 'Auth:DemoPassword = *' } | Select-Object -First 1
    if ($line) { $DemoPassword = $line.Substring('Auth:DemoPassword = '.Length) }
}
if (-not $DemoPassword) { throw "No demo password in user-secrets. Run .\scripts\set-dev-secrets.ps1 once." }

$tmp = Join-Path $env:TEMP 'apexpost-vuln-demo'
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
Set-Content -Path "$tmp\login.json" -Value (@{ userName = 'admin'; password = $DemoPassword } | ConvertTo-Json) -Encoding UTF8 -NoNewline
$tokenText = & curl.exe -k -s -X POST "$ApiBase/api/v2/auth/token" -H 'Content-Type: application/json' --data-binary "@$tmp\login.json"
$admin = ($tokenText | ConvertFrom-Json).accessToken
if (-not $admin) { throw "Sign-in as admin failed (is the API running at $ApiBase?): $tokenText" }

function Search-City([string]$city) {
    $url = "$ApiBase/api/v2/demo/tracking-numbers?city=" + [uri]::EscapeDataString($city)
    if (Test-Path "$tmp\body.json") { Remove-Item "$tmp\body.json" -Force }
    $result = "$(& curl.exe -k -s -o "$tmp\body.json" -w '%{http_code} %{time_total}' -H "Authorization: Bearer $admin" $url)".Split(' ')
    $body = ''
    if (Test-Path "$tmp\body.json") { $body = [string](Get-Content "$tmp\body.json" -Raw) }
    $count = '-'
    # Windows PowerShell 5.1 returns a JSON array as ONE pipeline object: parse into a variable first, then count.
    if ($result[0] -eq '200') { $parsed = $body | ConvertFrom-Json; $count = @($parsed).Count }
    $seconds = [double]::Parse($result[1], [Globalization.CultureInfo]::InvariantCulture)
    return ("city = {0,-38} -> HTTP {1}, {2} tracking numbers, {3:0.00} s" -f $city, $result[0], $count, $seconds)
}

Write-Host "SQL injection through the demo city search..." -ForegroundColor Cyan
$sql = @(
    (Search-City 'Northvale'),
    (Search-City "' OR 1=1--"),
    (Search-City "x' OR 'a'='a"),
    (Search-City "x'; WAITFOR DELAY '0:0:5'--")
)

Write-Host "Stored XSS: a shipment whose recipient name is HTML..." -ForegroundColor Cyan
$tracking = 'APX-6' + (Get-Random -Minimum 1000000 -Maximum 9999999)
$name = '<a href="https://example.org/verify">Verify your account</a><img src=x onerror=alert(1)>'
$parcel = @{ trackingNumber = $tracking; weightKg = 1.0; recipientName = $name; recipientPhone = '+44 20 7946 0199';
             recipientAddress = '8 Mill Lane'; recipientCity = 'Brightport' } | ConvertTo-Json
Set-Content -Path "$tmp\parcel.json" -Value $parcel -Encoding UTF8 -NoNewline
$created = & curl.exe -k -s -o NUL -w '%{http_code}' -X POST "$ApiBase/api/v2/shipments" -H "Authorization: Bearer $admin" -H 'Content-Type: application/json' --data-binary "@$tmp\parcel.json"
$xss = @(
    "POST /api/v2/shipments with recipientName = $name -> HTTP $created",
    "Open $AdminBase/shipments/$tracking (signed in as admin) and press F12 > Console:",
    "  vulnerable: the name is a real link 'Verify your account' and the console shows the CSP blocking the inline onerror script",
    "  fixed:      the name is shown as text, exactly as typed"
)

$md.Add("## Live checks against $ApiBase ($(Get-Date -Format 'yyyy-MM-dd HH:mm'))")
$md.Add('')
Add-Block 'SQL injection: GET /api/v2/demo/tracking-numbers' $sql
Add-Block 'Stored XSS: shipment for the Admin panel' $xss
Add-Block 'Insecure storage: look in the browser' @(
    "Sign in at $AdminBase, then F12 > Application > Local Storage > $AdminBase",
    "  vulnerable: key apexpost.accessToken holds the raw JWT (decode the middle part in Burp Decoder, never on a website)",
    "  fixed:      no apexpost.accessToken; Session Storage only holds an encrypted, unreadable value"
)
if (Test-Path $out) { Add-Content -Path $out -Value $md -Encoding UTF8 } else { $md | Set-Content -Path $out -Encoding UTF8 }
$sql | ForEach-Object { Write-Host "  $_" }
$xss | ForEach-Object { Write-Host "  $_" }
Write-Host "Written: $out" -ForegroundColor Green
