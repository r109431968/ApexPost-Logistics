# sonar-scan.ps1  -  Week 6 (A1 + A2): SonarQube analysis of ApexPost.slnx with coverlet coverage, saved as evidence.
#
# Run from the repository root (Docker SonarQube must be running):
#   $env:SONAR_TOKEN = '<your SonarQube token>'          # My Account > Security > Generate Tokens, type USER token (squ_...)
#   powershell -ExecutionPolicy Bypass -File .\scripts\sonar-scan.ps1 -Label baseline
#
#   -Label        name of this run: "baseline" (before any fix), "after" (after the fixes), or any other word.
#                 It is also sent as the project version, so the "previous version" new-code period of SonarQube
#                 treats everything changed after the baseline as NEW code (that is what the quality gate checks).
#   -Version      the project version sent to SonarQube (default = -Label). Use it to save an extra run under its own folder
#                 without moving the new-code period, e.g.  -Label after-1 -Version after
#   -SonarUrl     the SonarQube server (default http://localhost:9000)
#   -ProjectKey   the SonarQube project key (default ApexPost-Logistics, the project created in SonarQube)
#   -Token        a SonarQube token; when left out, $env:SONAR_TOKEN is used. The token is never written to a file.
#   -NoScm        do not use git blame: SonarQube then finds "new code" by comparing the lines with the previous analysis.
#                 Used for the week6-vuln-demo project, whose commits are older than its first analysis.
#
# Steps:
#   1. dotnet sonarscanner begin   (coverage = coverlet OpenCover; generated code and EF migrations are not analysed)
#   2. dotnet build ApexPost.slnx
#   3. dotnet test with coverlet    ->  TestResults\<run id>\coverage.opencover.xml per test project
#   4. dotnet sonarscanner end, then wait until the server has processed the report
#   5. save quality gate, measures, issues and hotspots (JSON + summary.md) in docs\week6\sonar\<Label>\
#   6. save "dotnet list package --vulnerable --include-transitive" in docs\week6\sast\<Label>-vulnerable-packages.txt
#
# Needs: the .NET 10 SDK, SQL Server LocalDB (integration tests) and the SonarQube container.
# The MAUI app (ApexPost.Courier) is not in ApexPost.slnx, so it is not part of this analysis (mobile is out of scope this week).
param(
    [string]$Label = "baseline",
    [string]$Version = "",
    [string]$SonarUrl = "http://localhost:9000",
    [string]$ProjectKey = "ApexPost-Logistics",
    [string]$ProjectName = "ApexPost-Logistics",
    [string]$Token = $env:SONAR_TOKEN,
    [switch]$NoScm
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $root

if ([string]::IsNullOrWhiteSpace($Token)) {
    throw "No SonarQube token. Create one in SonarQube (My Account > Security), then run:  `$env:SONAR_TOKEN = '<token>'"
}
if ($Label -notmatch '^[A-Za-z0-9._-]+$') {
    throw "Use only letters, digits, '.', '_' or '-' in -Label."
}
if ([string]::IsNullOrWhiteSpace($Version)) { $Version = $Label }
if ($Version -notmatch '^[A-Za-z0-9._-]+$') {
    throw "Use only letters, digits, '.', '_' or '-' in -Version."
}

# Basic auth with the token as the user name works on every SonarQube version.
$basic = [Convert]::ToBase64String([Text.Encoding]::ASCII.GetBytes("${Token}:"))
$headers = @{ Authorization = "Basic $basic" }

function Get-Sonar([string]$path) {
    try {
        Invoke-RestMethod -Uri ($SonarUrl.TrimEnd('/') + $path) -Headers $headers -Method Get
    } catch [System.Net.WebException] {
        $code = 0
        if ($null -ne $_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
        if ($code -eq 401 -or $code -eq 403) {
            throw "SonarQube answered $code for $path. Analysis tokens (sqp_..., sqa_...) may only run an analysis; reading the results needs a USER token (squ_...): My Account > Security > Generate Tokens > Type: User Token."
        }
        throw
    }
}

function Write-Step([string]$text) {
    Write-Host ""
    Write-Host "=== $text" -ForegroundColor Cyan
}

# ---------------------------------------------------------------- 0. tools and a clean start
Write-Step "Checking tools"
$scanner = dotnet tool list --global | Select-String -SimpleMatch 'dotnet-sonarscanner'
if (-not $scanner) {
    Write-Host "Installing dotnet-sonarscanner (global tool)..."
    dotnet tool install --global dotnet-sonarscanner
    if ($LASTEXITCODE -ne 0) { throw "Could not install dotnet-sonarscanner." }
}
try {
    $status = Get-Sonar "/api/system/status"
    Write-Host "SonarQube $($status.version) is $($status.status) at $SonarUrl"
} catch {
    throw "SonarQube is not reachable at $SonarUrl. Start the Docker container first (docker start week6-sonarqube)."
}
# Check the token before a long build: a typo or a placeholder such as '<token>' fails here with a clear message.
if (-not (Get-Sonar "/api/authentication/validate").valid) {
    throw "SonarQube does not accept the token in SONAR_TOKEN. Set your real user token (squ_...):  `$env:SONAR_TOKEN = 'squ_...'"
}

# MSBuild worker nodes of an earlier build keep the scanner's DLLs in .sonarqube open, so stop them before cleaning up.
dotnet build-server shutdown | Out-Null

$results = Join-Path $root 'TestResults'
foreach ($folder in @($results, (Join-Path $root '.sonarqube'))) {
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
}

# ---------------------------------------------------------------- 1. begin
Write-Step "1/6 sonarscanner begin ($Label)"
$exclusions = '**/bin/**,**/obj/**,**/Migrations/**,**/Generated/**,**/wwwroot/lib/**,**/node_modules/**'   # node_modules: Playwright (scripts/admin-screenshots), git-ignored
$coverageExclusions = '**/ApexPost.Courier.Offline.Harness/**,**/ApexPost.Client.Demo/**'
$scmArgs = @()
if ($NoScm) { $scmArgs = @('/d:sonar.scm.disabled=true') }
dotnet sonarscanner begin `
    /k:"$ProjectKey" /n:"$ProjectName" /v:"$Version" `
    /d:sonar.host.url="$SonarUrl" `
    /d:sonar.token="$Token" `
    /d:sonar.cs.opencover.reportsPaths="TestResults/**/coverage.opencover.xml" `
    /d:sonar.exclusions="$exclusions" `
    /d:sonar.coverage.exclusions="$coverageExclusions" `
    @scmArgs
if ($LASTEXITCODE -ne 0) { throw "sonarscanner begin failed." }

# ---------------------------------------------------------------- 2. build
Write-Step "2/6 dotnet build"
# Warnings must not stop the analysis build: SonarQube needs to SEE them. Directory.Build.props still treats warnings as errors
# in a normal build; only this scan build overrides it.
dotnet build ApexPost.slnx --no-incremental -c Debug -p:TreatWarningsAsErrors=false -nodeReuse:false
if ($LASTEXITCODE -ne 0) { throw "Build failed. Fix the build, then run the scan again." }

# ---------------------------------------------------------------- 3. tests + coverage
Write-Step "3/6 dotnet test with coverlet"
dotnet test ApexPost.slnx --no-build -c Debug --settings coverlet.runsettings --collect:"XPlat Code Coverage" --results-directory "$results"
$testExit = $LASTEXITCODE
$coverageFiles = @(Get-ChildItem -Path $results -Recurse -Filter 'coverage.opencover.xml' -ErrorAction SilentlyContinue)
Write-Host "Coverage files: $($coverageFiles.Count)"
if ($testExit -ne 0) {
    Write-Warning "Some tests failed (exit code $testExit). The analysis goes on, but fix the tests before you compare numbers."
}

# ---------------------------------------------------------------- 4. end + wait
Write-Step "4/6 sonarscanner end"
dotnet sonarscanner end /d:sonar.token="$Token"
if ($LASTEXITCODE -ne 0) { throw "sonarscanner end failed." }

$reportTask = Join-Path $root '.sonarqube\out\.sonar\report-task.txt'
if (Test-Path $reportTask) {
    $line = Get-Content $reportTask | Where-Object { $_ -like 'ceTaskId=*' } | Select-Object -First 1
    if ($line) {
        $ceTaskId = $line.Substring('ceTaskId='.Length)
        Write-Host "Waiting for SonarQube to process the report (task $ceTaskId)..."
        $task = $null
        for ($i = 0; $i -lt 120; $i++) {
            $task = (Get-Sonar "/api/ce/task?id=$ceTaskId").task
            if (@('SUCCESS', 'FAILED', 'CANCELED') -contains $task.status) { break }
            Start-Sleep -Seconds 5
        }
        if ($task.status -ne 'SUCCESS') { throw "SonarQube could not process the report: $($task.status) $($task.errorMessage)" }
    }
} else {
    Write-Warning "report-task.txt not found; waiting 30 seconds before reading the results."
    Start-Sleep -Seconds 30
}

# ---------------------------------------------------------------- 5. export the results
Write-Step "5/6 saving the results in docs\week6\sonar\$Label"
$outDir = Join-Path $root "docs\week6\sonar\$Label"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function Save-Json($object, [string]$name) {
    ConvertTo-Json -InputObject $object -Depth 30 | Set-Content -Path (Join-Path $outDir $name) -Encoding UTF8
}

function Get-AllPages([string]$pathWithoutPage, [string]$itemsProperty) {
    $items = New-Object System.Collections.Generic.List[object]
    $page = 1
    while ($true) {
        $response = Get-Sonar "$pathWithoutPage&ps=500&p=$page"
        foreach ($item in @($response.$itemsProperty)) { if ($null -ne $item) { $items.Add($item) } }
        $total = if ($null -ne $response.paging) { [int]$response.paging.total } else { [int]$response.total }
        if ($items.Count -ge $total -or $page -ge 20 -or @($response.$itemsProperty).Count -eq 0) { break }
        $page++
    }
    return ,$items.ToArray()
}

# Quality gate
$gate = Get-Sonar "/api/qualitygates/project_status?projectKey=$ProjectKey"
Save-Json $gate 'quality-gate.json'

# Measures: only ask for metrics this server knows (Standard and MQR modes have different keys).
$available = @((Get-Sonar "/api/metrics/search?ps=500").metrics | ForEach-Object { $_.key })
$wanted = @(
    'alert_status', 'ncloc',
    'bugs', 'vulnerabilities', 'code_smells', 'security_hotspots', 'security_hotspots_reviewed',
    'software_quality_reliability_issues', 'software_quality_security_issues', 'software_quality_maintainability_issues',
    'software_quality_blocker_issues', 'software_quality_high_issues',
    'violations', 'blocker_violations', 'critical_violations', 'major_violations',
    'reliability_rating', 'security_rating', 'security_review_rating', 'sqale_rating',
    'coverage', 'line_coverage', 'branch_coverage', 'lines_to_cover', 'uncovered_lines',
    'duplicated_lines_density', 'duplicated_blocks', 'duplicated_lines',
    'sqale_index', 'sqale_debt_ratio',
    'software_quality_maintainability_remediation_effort', 'software_quality_maintainability_debt_ratio',
    'cognitive_complexity', 'complexity'
)
$metricKeys = ($wanted | Where-Object { $available -contains $_ }) -join ','
$measures = Get-Sonar "/api/measures/component?component=$ProjectKey&metricKeys=$metricKeys"
Save-Json $measures 'measures.json'

# Issues (open only). "components" is the current parameter name; older servers use "componentKeys".
try {
    $issues = Get-AllPages "/api/issues/search?components=$ProjectKey&resolved=false" 'issues'
} catch {
    $issues = Get-AllPages "/api/issues/search?componentKeys=$ProjectKey&resolved=false" 'issues'
}
Save-Json $issues 'issues.json'

# Security hotspots
try {
    $hotspots = Get-AllPages "/api/hotspots/search?projectKey=$ProjectKey" 'hotspots'
} catch {
    $hotspots = Get-AllPages "/api/hotspots/search?project=$ProjectKey" 'hotspots'
}
Save-Json $hotspots 'hotspots.json'

# Coverage by file (line coverage). Explains the overall number: which projects and files hold the uncovered lines,
# and how much of it is new code. Optional: a failure here does not stop the script.
$coverageRows = @()
try {
    $tree = Get-AllPages "/api/measures/component_tree?component=$ProjectKey&qualifiers=FIL&metricKeys=lines_to_cover,uncovered_lines,new_lines_to_cover,new_uncovered_lines" 'components'
    foreach ($file in $tree) {
        $row = [ordered]@{ Path = $file.path; LinesToCover = 0; Uncovered = 0; NewLinesToCover = 0; NewUncovered = 0 }
        foreach ($m in @($file.measures)) {
            $value = $m.value
            if ($null -eq $value -and $null -ne $m.period) { $value = $m.period.value }
            if ($null -eq $value -and $null -ne $m.periods) { $value = @($m.periods)[0].value }
            if ($null -eq $value) { continue }
            if ($m.metric -eq 'lines_to_cover') { $row['LinesToCover'] = [int]$value }
            elseif ($m.metric -eq 'uncovered_lines') { $row['Uncovered'] = [int]$value }
            elseif ($m.metric -eq 'new_lines_to_cover') { $row['NewLinesToCover'] = [int]$value }
            elseif ($m.metric -eq 'new_uncovered_lines') { $row['NewUncovered'] = [int]$value }
        }
        if ($row['LinesToCover'] -gt 0) { $coverageRows += New-Object PSObject -Property $row }
    }
    Save-Json $coverageRows 'coverage-by-file.json'
} catch {
    Write-Host "  (coverage by file not exported: $($_.Exception.Message))" -ForegroundColor Yellow
}

# summary.md: the numbers for QUALITY-REPORT.md
$md = New-Object System.Collections.Generic.List[string]
$md.Add("# SonarQube results: $Label")
$md.Add("")
$md.Add("Generated by scripts/sonar-scan.ps1 on $(Get-Date -Format 'yyyy-MM-dd HH:mm') against SonarQube $($status.version).")
$md.Add("Tests exit code: $testExit. Coverage files imported: $($coverageFiles.Count).")
$md.Add("")
$md.Add("## Quality gate: $($gate.projectStatus.status)")
$md.Add("")
$md.Add("| Condition | Comparator | Threshold | Actual | Status |")
$md.Add("|---|---|---|---|---|")
foreach ($c in @($gate.projectStatus.conditions)) {
    if ($null -eq $c) { continue }
    $md.Add("| $($c.metricKey) | $($c.comparator) | $($c.errorThreshold) | $($c.actualValue) | $($c.status) |")
}
$md.Add("")
$md.Add("## Measures (overall code)")
$md.Add("")
$md.Add("| Metric | Value |")
$md.Add("|---|---|")
foreach ($m in @($measures.component.measures | Sort-Object metric)) {
    if ($null -eq $m) { continue }
    $value = if ($null -ne $m.value) { $m.value } elseif ($null -ne $m.period) { "$($m.period.value) (new code)" } else { "" }
    $md.Add("| $($m.metric) | $value |")
}
$md.Add("")
$md.Add("## Open issues by type and severity ($($issues.Count) in total)")
$md.Add("")
$severities = @('BLOCKER', 'CRITICAL', 'MAJOR', 'MINOR', 'INFO')
$md.Add("| Type | " + ($severities -join ' | ') + " | Total |")
$md.Add("|---|" + ('---|' * ($severities.Count + 1)))
foreach ($type in @('BUG', 'VULNERABILITY', 'CODE_SMELL')) {
    $ofType = @($issues | Where-Object { $_.type -eq $type })
    $cells = foreach ($s in $severities) { @($ofType | Where-Object { $_.severity -eq $s }).Count }
    $md.Add("| $type | " + ($cells -join ' | ') + " | $($ofType.Count) |")
}
$md.Add("")
$md.Add("## Most frequent rules")
$md.Add("")
$md.Add("| Rule | Count |")
$md.Add("|---|---|")
foreach ($g in @($issues | Group-Object rule | Sort-Object Count -Descending | Select-Object -First 20)) {
    if ($null -eq $g) { continue }
    $md.Add("| $($g.Name) | $($g.Count) |")
}
$md.Add("")
$md.Add("## Security hotspots ($($hotspots.Count) in total)")
$md.Add("")
$md.Add("| Probability | Status | Count |")
$md.Add("|---|---|---|")
foreach ($g in @($hotspots | Group-Object vulnerabilityProbability, status | Sort-Object Name)) {
    if ($null -eq $g) { continue }
    $parts = $g.Name -split ', '
    $md.Add("| $($parts[0]) | $($parts[1]) | $($g.Count) |")
}
if ($coverageRows.Count -gt 0) {
    $md.Add("")
    $md.Add("## Line coverage by project")
    $md.Add("")
    $md.Add("| Project | Lines to cover | Uncovered | Line coverage | New lines to cover | New uncovered |")
    $md.Add("|---|---|---|---|---|---|")
    foreach ($g in @($coverageRows | Group-Object { ($_.Path -split '/')[0] } | Sort-Object Name)) {
        $toCover = [int](($g.Group | Measure-Object -Property LinesToCover -Sum).Sum)
        $uncovered = [int](($g.Group | Measure-Object -Property Uncovered -Sum).Sum)
        $newToCover = [int](($g.Group | Measure-Object -Property NewLinesToCover -Sum).Sum)
        $newUncovered = [int](($g.Group | Measure-Object -Property NewUncovered -Sum).Sum)
        $percent = '{0:0.0} %' -f (100.0 * ($toCover - $uncovered) / $toCover)
        $md.Add("| $($g.Name) | $toCover | $uncovered | $percent | $newToCover | $newUncovered |")
    }
    $md.Add("")
    $md.Add("## Files with the most uncovered lines (top 20)")
    $md.Add("")
    $md.Add("| File | Lines to cover | Uncovered | New uncovered |")
    $md.Add("|---|---|---|---|")
    foreach ($r in @($coverageRows | Sort-Object -Property Uncovered -Descending | Select-Object -First 20)) {
        $md.Add("| $($r.Path) | $($r.LinesToCover) | $($r.Uncovered) | $($r.NewUncovered) |")
    }
}
$md | Set-Content -Path (Join-Path $outDir 'summary.md') -Encoding UTF8

# ---------------------------------------------------------------- 6. vulnerable packages (second SAST tool)
Write-Step "6/6 dotnet list package --vulnerable --include-transitive"
$sastDir = Join-Path $root 'docs\week6\sast'
New-Item -ItemType Directory -Force -Path $sastDir | Out-Null
$packagesFile = Join-Path $sastDir "$Label-vulnerable-packages.txt"
# Windows PowerShell turns stderr lines of a redirected native command into errors; do not let that stop the script here.
$ErrorActionPreference = 'Continue'
dotnet list ApexPost.slnx package --vulnerable --include-transitive 2>&1 | Out-String | Set-Content -Path $packagesFile -Encoding UTF8

Write-Host ""
Write-Host "Done." -ForegroundColor Green
Write-Host "  Quality gate : $($gate.projectStatus.status)"
Write-Host "  Open issues  : $($issues.Count)   Hotspots: $($hotspots.Count)"
Write-Host "  Evidence     : docs\week6\sonar\$Label\ (summary.md, issues.json, hotspots.json, measures.json, quality-gate.json, coverage-by-file.json)"
Write-Host "  Packages     : docs\week6\sast\$Label-vulnerable-packages.txt"
Write-Host "  Dashboard    : $SonarUrl/dashboard?id=$ProjectKey   (take the screenshot for docs\week6\)"
