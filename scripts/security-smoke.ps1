# security-smoke.ps1  -  Week 6 (A3): repeats the Burp test plan B-01..B-17 (SECURITY-FINDINGS.md section 4) as plain HTTP
# requests and writes the results as a table. It is the automatic RE-TEST next to the Burp screenshots, not a replacement:
# Burp shows a request being changed by hand; this script shows that every case still answers the same way after the fixes.
#
#   powershell -ExecutionPolicy Bypass -File .\scripts\security-smoke.ps1 -Label after
#
# "Before" evidence on the old code (the script is not on that branch, so copy it out first):
#   Copy-Item .\scripts\security-smoke.ps1 $env:TEMP\security-smoke.ps1
#   git checkout week6-baseline        (start the API of that branch)
#   powershell -ExecutionPolicy Bypass -File $env:TEMP\security-smoke.ps1 -RepoRoot E:\ApexPost -Label before
#   git checkout week6-security-admin  (the untracked docs\week6\a3-security-smoke-before.md stays and can be committed)
#
# Writes docs\week6\a3-security-smoke-<Label>.md. Only the local API/Web on localhost are tested, only fictional data is used.
# B-16 (rate limit) blocks sign-ins for up to a minute, so it runs last. With the API started by week6-run.ps1 -TokenMinutes 1
# or 2, B-04 waits for a real token to expire; with longer tokens B-04 is left for Burp (MANUAL).
param(
    [string]$Label = 'after',
    [string]$ApiBase = 'https://localhost:7241',
    [string]$WebBase = 'https://localhost:7141',
    [string]$RepoRoot = '',
    [string]$DemoPassword = $env:APEXPOST_DEMO_PASSWORD,
    [string]$PartnerKey = $env:APEXPOST_PARTNER_KEY,
    [int]$TokenMinutes = 0,
    [switch]$SkipRateLimit
)

$ErrorActionPreference = 'Stop'
if (-not $RepoRoot) { $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path }
if ($Label -notmatch '^[A-Za-z0-9._-]+$') { throw "Use only letters, digits, '.', '_' or '-' in -Label." }
$apiProject = Join-Path $RepoRoot 'ApexPost.Api'
$tmp = Join-Path $env:TEMP 'apexpost-security-smoke'
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
$results = New-Object System.Collections.Generic.List[object]
$fixedTraceId = '0af7651916cd43dd8448eb211c80319c'

# ---------------------------------------------------------------- helpers
function Get-DevSecret([string]$name) {
    $line = & dotnet user-secrets list --project $apiProject | Where-Object { $_ -like "$name = *" } | Select-Object -First 1
    if ($line) { return $line.Substring($name.Length + 3) }
    return $null
}

function Invoke-Http {
    param([string]$Method = 'GET', [string]$Url, [string[]]$Headers = @(), [string]$Json = '')
    $headerFile = Join-Path $tmp 'response-headers.txt'
    $bodyFile = Join-Path $tmp 'response-body.txt'
    $requestFile = Join-Path $tmp 'request.json'
    foreach ($file in @($headerFile, $bodyFile)) { if (Test-Path $file) { Remove-Item $file -Force } }
    $curlArgs = @('-k', '-s', '--max-time', '30', '-D', $headerFile, '-o', $bodyFile, '-w', '%{http_code} %{time_total}', '-X', $Method, $Url)
    foreach ($header in $Headers) { $curlArgs += @('-H', $header) }
    if ($Json) {
        Set-Content -Path $requestFile -Value $Json -Encoding UTF8 -NoNewline
        $curlArgs += @('-H', 'Content-Type: application/json', '--data-binary', "@$requestFile")
    }
    $out = "$(& curl.exe @curlArgs)".Trim().Split(' ')
    $headersText = ''
    $bodyText = ''
    if (Test-Path $headerFile) { $headersText = [string](Get-Content $headerFile -Raw) }
    if (Test-Path $bodyFile) { $bodyText = [string](Get-Content $bodyFile -Raw -Encoding UTF8) }
    $seconds = 0.0
    if ($out.Count -gt 1) { $seconds = [double]::Parse($out[1], [Globalization.CultureInfo]::InvariantCulture) }
    return [pscustomobject]@{ Status = [int]$out[0]; Seconds = $seconds; Headers = $headersText; Body = $bodyText }
}

function Get-Header($response, [string]$name) {
    $values = @()
    foreach ($line in ($response.Headers -split "`r?`n")) {
        if ($line -like "${name}:*") { $values += $line.Substring($name.Length + 1).Trim() }
    }
    return ($values -join ' | ')
}

function Add-Result([string]$id, [string]$check, [string]$expected, [string]$actual, [string]$result) {
    $results.Add([pscustomobject]@{ Id = $id; Check = $check; Expected = $expected; Actual = $actual; Result = $result })
    $color = 'Gray'
    if ($result -eq 'PASS') { $color = 'Green' } elseif ($result -eq 'FAIL') { $color = 'Red' } elseif ($result -eq 'MANUAL') { $color = 'Yellow' }
    Write-Host ("{0,-5} {1,-7} {2}: {3}" -f $id, $result, $check, $actual) -ForegroundColor $color
}

function PassIf([bool]$condition) { if ($condition) { return 'PASS' } return 'FAIL' }

function ConvertFrom-Base64Url([string]$text) {
    $padded = $text.Replace('-', '+').Replace('_', '/')
    switch ($padded.Length % 4) { 2 { $padded += '==' } 3 { $padded += '=' } }
    return [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($padded))
}

function ConvertTo-Base64Url([string]$text) {
    return [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($text)).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

function Get-Token([string]$user) {
    $response = Invoke-Http -Method POST -Url "$ApiBase/api/v2/auth/token" -Json (@{ userName = $user; password = $DemoPassword } | ConvertTo-Json)
    if ($response.Status -ne 200) { throw "Sign-in as $user answered HTTP $($response.Status): $($response.Body)" }
    return ($response.Body | ConvertFrom-Json).accessToken
}

function Parcel([string]$tracking, [string]$name) {
    return (@{ trackingNumber = $tracking; weightKg = 1.2; recipientName = $name; recipientPhone = '+44 20 7946 0150';
               recipientAddress = '3 Quay Street'; recipientCity = 'Brightport' } | ConvertTo-Json)
}

function NewTracking { return 'APX-5' + (Get-Random -Minimum 1000000 -Maximum 9999999) }

# ---------------------------------------------------------------- set-up
if (-not $DemoPassword) { $DemoPassword = Get-DevSecret 'Auth:DemoPassword' }
if (-not $PartnerKey) { $PartnerKey = Get-DevSecret 'Partner:ApiKey' }
if (-not $DemoPassword) { throw "No demo password in user-secrets. Run .\scripts\set-dev-secrets.ps1 once." }
if ($TokenMinutes -le 0) {
    $TokenMinutes = 15
    $saved = Join-Path $env:TEMP 'apexpost-week6-run.tokenminutes'
    if (Test-Path $saved) { $TokenMinutes = [int](Get-Content $saved -Raw).Trim() }
}
$probe = Invoke-Http -Url "$ApiBase/api/v2/shipments"
if ($probe.Status -eq 0) { throw "The API does not answer at $ApiBase. Start it first (scripts\week6-run.ps1)." }

$branch = (& git -C $RepoRoot rev-parse --abbrev-ref HEAD) + ' @ ' + (& git -C $RepoRoot rev-parse --short HEAD)
Write-Host "Security smoke test '$Label' against $ApiBase (code: $branch, token lifetime $TokenMinutes min)" -ForegroundColor Cyan

$courier7 = Get-Token 'courier007'
$courier7IssuedAt = Get-Date
$courier8 = Get-Token 'courier008'
$admin = Get-Token 'admin'

# ---------------------------------------------------------------- B-01..B-04 authentication
$r = Invoke-Http -Url "$ApiBase/api/v2/shipments/APX-10000001"
$www = Get-Header $r 'WWW-Authenticate'
Add-Result 'B-01' 'no JWT' '401 + WWW-Authenticate: Bearer' "HTTP $($r.Status), WWW-Authenticate: $www" (PassIf ($r.Status -eq 401 -and $www -like 'Bearer*'))

$parts = $courier7.Split('.')
$payload = ConvertFrom-Base64Url $parts[1]
$tamperedPayload = $payload.Replace('"role":"Courier"', '"role":"Admin"')
$tampered = $parts[0] + '.' + (ConvertTo-Base64Url $tamperedPayload) + '.' + $parts[2]
$r = Invoke-Http -Method DELETE -Url "$ApiBase/api/v2/shipments/APX-99999998" -Headers @("Authorization: Bearer $tampered")
$www = Get-Header $r 'WWW-Authenticate'
Add-Result 'B-02' 'role Courier -> Admin in the payload, old signature' '401 invalid_token' "payload changed: $($payload -ne $tamperedPayload); HTTP $($r.Status), $www" (PassIf ($r.Status -eq 401 -and $payload -ne $tamperedPayload))

$noneHeader = ConvertTo-Base64Url '{"alg":"none","typ":"JWT"}'
$noneToken = $noneHeader + '.' + (ConvertTo-Base64Url $tamperedPayload) + '.'
$r = Invoke-Http -Url "$ApiBase/api/v2/shipments?page=1&pageSize=1" -Headers @("Authorization: Bearer $noneToken")
Add-Result 'B-03' 'alg:none, no signature' '401' "HTTP $($r.Status), $(Get-Header $r 'WWW-Authenticate')" (PassIf ($r.Status -eq 401))

# ---------------------------------------------------------------- B-05, B-06 partner key
$r = Invoke-Http -Url "$ApiBase/api/v2/partner/shipments/APX-10000001"
Add-Result 'B-05' 'partner route without X-Api-Key' '401' "HTTP $($r.Status)" (PassIf ($r.Status -eq 401))
$r = Invoke-Http -Url "$ApiBase/api/v2/partner/shipments/APX-10000001" -Headers @('X-Api-Key: wrong')
Add-Result 'B-06' 'partner route with a wrong key' '401' "HTTP $($r.Status)" (PassIf ($r.Status -eq 401))

# ---------------------------------------------------------------- B-07..B-09 authorization
$scan = @{ courierId = 'courier-007'; scans = @(@{ scanId = 'scan::' + [guid]::NewGuid(); scanType = 'InTransit'; location = 'Northvale depot';
           scannedAtUtc = (Get-Date).ToUniversalTime().AddMinutes(-3).ToString('o') }) } | ConvertTo-Json -Depth 5
$null = Invoke-Http -Method POST -Url "$ApiBase/api/v2/shipments/APX-10000004/scans" -Headers @("Authorization: Bearer $courier7") -Json $scan
$r = Invoke-Http -Url "$ApiBase/api/v2/shipments/APX-10000004/scans" -Headers @("Authorization: Bearer $courier8")
$foreign = -1
if ($r.Status -eq 200) { $courier8Scans = $r.Body | ConvertFrom-Json; $foreign = @($courier8Scans | Where-Object { $_.courierId -eq 'courier-007' }).Count }
$adminView = Invoke-Http -Url "$ApiBase/api/v2/shipments/APX-10000004/scans" -Headers @("Authorization: Bearer $admin")
$all = 0
# Windows PowerShell 5.1 returns a JSON array as ONE pipeline object: parse into a variable first, then count.
if ($adminView.Status -eq 200) { $adminScans = $adminView.Body | ConvertFrom-Json; $all = @($adminScans).Count }
Add-Result 'B-07' "courier008 lists APX-10000004's scans (IDOR)" "200, 0 scans of courier-007" "HTTP $($r.Status), courier-007 scans visible to courier008: $foreign (admin sees $all)" (PassIf ($r.Status -eq 200 -and $foreign -eq 0))

$other = @{ courierId = 'courier-008'; scans = @(@{ scanId = 'scan::' + [guid]::NewGuid(); scanType = 'InTransit'; location = 'Northvale depot';
            scannedAtUtc = (Get-Date).ToUniversalTime().AddMinutes(-2).ToString('o') }) } | ConvertTo-Json -Depth 5
$r = Invoke-Http -Method POST -Url "$ApiBase/api/v2/shipments/APX-10000004/scans" -Headers @("Authorization: Bearer $courier7") -Json $other
Add-Result 'B-08' 'courier007 uploads as courier-008' '403' "HTTP $($r.Status)" (PassIf ($r.Status -eq 403))

$d = Invoke-Http -Method DELETE -Url "$ApiBase/api/v2/shipments/APX-10000001" -Headers @("Authorization: Bearer $courier7")
$c = Invoke-Http -Method POST -Url "$ApiBase/api/v2/shipments" -Headers @("Authorization: Bearer $courier7") -Json (Parcel (NewTracking) 'Role Test')
Add-Result 'B-09' 'courier007 deletes / creates (admin only)' '403, 403' "DELETE HTTP $($d.Status), POST HTTP $($c.Status)" (PassIf ($d.Status -eq 403 -and $c.Status -eq 403))

# ---------------------------------------------------------------- B-10..B-13 injection
$r = Invoke-Http -Url ("$ApiBase/api/v2/shipments?page=1&pageSize=50&city=" + [uri]::EscapeDataString("' OR 1=1--")) -Headers @("Authorization: Bearer $admin")
$count = -1
if ($r.Status -eq 200) { $count = [int]($r.Body | ConvertFrom-Json).totalCount }
$delay = Invoke-Http -Url ("$ApiBase/api/v2/shipments?city=" + [uri]::EscapeDataString("x'; WAITFOR DELAY '0:0:5'--")) -Headers @("Authorization: Bearer $admin")
Add-Result 'B-10' "city filter ' OR 1=1-- and WAITFOR DELAY 5 s" '200 with 0 items; answer in well under 5 s' ("HTTP $($r.Status), {0} items; WAITFOR request HTTP $($delay.Status) in {1:0.00} s" -f $count, $delay.Seconds) (PassIf ($r.Status -eq 200 -and $count -eq 0 -and $delay.Seconds -lt 4))

$sqlTracking = NewTracking
$sqlName = "x'); DROP TABLE Parcels;--"
$created = Invoke-Http -Method POST -Url "$ApiBase/api/v2/shipments" -Headers @("Authorization: Bearer $admin") -Json (Parcel $sqlTracking $sqlName)
$stored = ''
if ($created.Status -eq 201) {
    $read = Invoke-Http -Url "$ApiBase/api/v2/shipments/$sqlTracking" -Headers @("Authorization: Bearer $admin")
    if ($read.Status -eq 200) { $stored = ($read.Body | ConvertFrom-Json).recipient.name }
    $null = Invoke-Http -Method DELETE -Url "$ApiBase/api/v2/shipments/$sqlTracking" -Headers @("Authorization: Bearer $admin")
}
$list = Invoke-Http -Url "$ApiBase/api/v2/shipments?page=1&pageSize=1" -Headers @("Authorization: Bearer $admin")
Add-Result 'B-11' 'recipientName = x''); DROP TABLE Parcels;--' '201 stored as text (or 400); table still there' "create HTTP $($created.Status), stored name equal: $($stored -eq $sqlName); list afterwards HTTP $($list.Status)" (PassIf (($created.Status -eq 201 -and $stored -eq $sqlName -or $created.Status -eq 400) -and $list.Status -eq 200))

$xssTracking = NewTracking
$xssName = '<script>alert(1)</script>'
$created = Invoke-Http -Method POST -Url "$ApiBase/api/v2/shipments" -Headers @("Authorization: Bearer $admin") -Json (Parcel $xssTracking $xssName)
$rawInJson = $created.Body.Contains('<script>')
Add-Result 'B-12' 'recipientName = <script>alert(1)</script> (stored XSS)' 'stored as data; shown as text in the Admin panel' "create HTTP $($created.Status); raw <script> in the JSON answer: $rawInJson. Open https://localhost:7341/shipments/$xssTracking and take a3-12 (the name must appear as text)" 'MANUAL'

$r = Invoke-Http -Url ("$ApiBase/api/v2/shipments/" + [uri]::EscapeDataString('<script>alert(1)</script>')) -Headers @("Authorization: Bearer $admin")
$reflected = $r.Body.Contains('<script>')
Add-Result 'B-13' 'tracking number = <script> in the URL' '404, payload not reflected' "HTTP $($r.Status), Content-Type $(Get-Header $r 'Content-Type'), raw <script> in the body: $reflected" (PassIf ($r.Status -eq 404 -and -not $reflected))

# ---------------------------------------------------------------- B-14, B-15 headers and cookies
$r = Invoke-Http -Url "$ApiBase/api/v2/shipments?page=1&pageSize=1" -Headers @("Authorization: Bearer $admin")
$csp = Get-Header $r 'Content-Security-Policy'
$nosniff = Get-Header $r 'X-Content-Type-Options'
$frame = Get-Header $r 'X-Frame-Options'
$cache = Get-Header $r 'Cache-Control'
Add-Result 'B-14' 'API security headers' "CSP default-src 'none', nosniff, DENY, no-store" "CSP: '$csp'; X-Content-Type-Options: '$nosniff'; X-Frame-Options: '$frame'; Cache-Control: '$cache'" (PassIf ($csp -like "*default-src 'none'*" -and $nosniff -eq 'nosniff' -and $frame -eq 'DENY' -and $cache -like '*no-store*'))

$web = Invoke-Http -Url "$WebBase/Account/Login"
if ($web.Status -eq 0) {
    Add-Result 'B-15' 'Web security headers and cookies' 'CSP, nosniff, DENY; Secure HttpOnly SameSite cookies' "the Web app does not answer at $WebBase" 'SKIPPED'
} else {
    $wcsp = Get-Header $web 'Content-Security-Policy'
    $wnosniff = Get-Header $web 'X-Content-Type-Options'
    $wframe = Get-Header $web 'X-Frame-Options'
    $cookies = Get-Header $web 'Set-Cookie'
    # Every cookie on its own must carry all three flags (checking the joined text let a TempData cookie without Secure pass).
    $cookieOk = $true
    foreach ($cookie in ($cookies -split ' \| ' | Where-Object { $_ })) {
        if ($cookie -notlike '*; secure*' -or $cookie -notlike '*; httponly*' -or $cookie -notlike '*; samesite=strict*') { $cookieOk = $false }
    }
    Add-Result 'B-15' 'Web /Account/Login headers and cookies' 'CSP, nosniff, DENY; cookies Secure, HttpOnly, SameSite' "HTTP $($web.Status); CSP set: $($wcsp -ne ''); nosniff: '$wnosniff'; X-Frame-Options: '$wframe'; Set-Cookie: $cookies" (PassIf ($wcsp -ne '' -and $wnosniff -eq 'nosniff' -and $wframe -ne '' -and $cookieOk))
}

# ---------------------------------------------------------------- B-17 trace header
$r = Invoke-Http -Url "$ApiBase/api/v2/shipments/APX-10000001" -Headers @("Authorization: Bearer $admin", "traceparent: 00-$fixedTraceId-b7ad6b7169203331-01")
$correlation = Get-Header $r 'X-Correlation-Id'
Add-Result 'B-17' 'traceparent with a fixed trace id' "X-Correlation-Id = $fixedTraceId" "HTTP $($r.Status), X-Correlation-Id: '$correlation'" (PassIf ($correlation -eq $fixedTraceId))

# ---------------------------------------------------------------- B-16 rate limit (blocks sign-ins for up to a minute)
if ($SkipRateLimit) {
    Add-Result 'B-16' 'sign-in rate limit' '429 after 10 sign-ins a minute' 'skipped (-SkipRateLimit)' 'SKIPPED'
} else {
    $codes = @()
    for ($i = 1; $i -le 12; $i++) {
        $attempt = Invoke-Http -Method POST -Url "$ApiBase/api/v2/auth/token" -Json '{"userName":"admin","password":"not-the-password"}'
        $codes += $attempt.Status
        if ($attempt.Status -eq 429) { break }
    }
    $retry = Get-Header $attempt 'Retry-After'
    Add-Result 'B-16' 'wrong sign-ins in a row' '401 ... then 429' ("answers: {0}; 429 at attempt {1} (this run already signed in 3 times); Retry-After: '{2}'" -f ($codes -join ','), $codes.Count, $retry) (PassIf ($codes -contains 429 -and $codes[0] -eq 401))
}

# ---------------------------------------------------------------- B-04 expired token (needs short tokens)
if ($TokenMinutes -le 3) {
    $expiresAt = $courier7IssuedAt.AddMinutes($TokenMinutes).AddSeconds(35)   # lifetime + 30 s clock skew + 5 s
    $wait = [int][Math]::Ceiling(($expiresAt - (Get-Date)).TotalSeconds)
    if ($wait -gt 0) { Write-Host "B-04: waiting $wait s until courier007's first token has expired..." -ForegroundColor Cyan; Start-Sleep -Seconds $wait }
    $r = Invoke-Http -Url "$ApiBase/api/v2/shipments?page=1&pageSize=1" -Headers @("Authorization: Bearer $courier7")
    $www = Get-Header $r 'WWW-Authenticate'
    Add-Result 'B-04' "token older than its lifetime ($TokenMinutes min + 30 s skew)" '401 invalid_token, "The token expired"' "HTTP $($r.Status), $www" (PassIf ($r.Status -eq 401 -and $www -like '*expired*'))
} else {
    Add-Result 'B-04' 'expired token' '401 invalid_token, "The token expired"' "tokens live $TokenMinutes min here; test it in Burp with a token older than that, or start week6-run.ps1 -TokenMinutes 1 and run this again" 'MANUAL'
}

# ---------------------------------------------------------------- report
$sorted = $results | Sort-Object Id
$pass = @($sorted | Where-Object { $_.Result -eq 'PASS' }).Count
$fail = @($sorted | Where-Object { $_.Result -eq 'FAIL' }).Count
$md = New-Object System.Collections.Generic.List[string]
$md.Add("# A3 security smoke test: $Label")
$md.Add("")
$md.Add("Run by scripts/security-smoke.ps1 on $(Get-Date -Format 'yyyy-MM-dd HH:mm') against $ApiBase and $WebBase.")
$md.Add("Code: $branch. Token lifetime: $TokenMinutes min. Result: $pass PASS, $fail FAIL, the rest MANUAL/SKIPPED.")
$md.Add("The same cases are tested by hand in Burp (SECURITY-FINDINGS.md section 4, screenshots a3-*.png).")
$md.Add("")
$md.Add("| # | Check | Expected | Actual | Result |")
$md.Add("|---|---|---|---|---|")
foreach ($row in $sorted) {
    $cells = @($row.Id, $row.Check, $row.Expected, $row.Actual, $row.Result) | ForEach-Object { "$_".Replace('|', '/').Replace("`r", ' ').Replace("`n", ' ') }
    $md.Add('| ' + ($cells -join ' | ') + ' |')
}
$outFile = Join-Path $RepoRoot "docs\week6\a3-security-smoke-$Label.md"
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $outFile) | Out-Null
$md | Set-Content -Path $outFile -Encoding UTF8
Write-Host ""
Write-Host "$pass PASS, $fail FAIL. Report: $outFile" -ForegroundColor $(if ($fail -eq 0) { 'Green' } else { 'Yellow' })
if ($Label -ne 'before' -and $fail -gt 0) { Write-Host "A FAIL on the fixed code is a finding: tell me the row." -ForegroundColor Yellow }
