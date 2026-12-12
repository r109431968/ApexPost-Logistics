# capture-dump.ps1  -  Week 6 (A4, investigation 3): takes a memory dump of the running API with dotnet-dump, analyses it and keeps
# ONLY the text output (docs\week6\a4-3-dump-analysis.txt). The dump itself is written to %TEMP% (outside the repository) and
# deleted afterwards: a dump holds the process memory, secrets included, and must never be committed.
#
#   powershell -ExecutionPolicy Bypass -File .\scripts\capture-dump.ps1              # after debug-load.ps1 -Scenario leak
#   powershell -ExecutionPolicy Bypass -File .\scripts\capture-dump.ps1 -KeepDump    # keep it in %TEMP% to open it in Visual Studio
#
# Run the API WITHOUT the Visual Studio debugger for this one (week6-run.ps1 -NoWeb, or dotnet run): dotnet-dump attaches through
# the runtime's diagnostics port.
param(
    [string]$ProcessName = 'ApexPost.Api',
    [string]$TypeName = 'ApexPost.Api.DebugDemo.LookupSnapshot',
    [string]$Label = '',
    [switch]$KeepDump
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$suffix = ''
if ($Label) { $suffix = "-$Label" }
$outFile = Join-Path $root "docs\week6\a4-3-dump-analysis$suffix.txt"

# dotnet-dump is a .NET global tool; install it once if it is missing.
$tools = Join-Path $env:USERPROFILE '.dotnet\tools'
if (-not (Get-Command dotnet-dump -ErrorAction SilentlyContinue)) {
    if (-not (Test-Path (Join-Path $tools 'dotnet-dump.exe'))) {
        Write-Host "Installing dotnet-dump (dotnet tool install --global dotnet-dump)..." -ForegroundColor Cyan
        & dotnet tool install --global dotnet-dump
        if ($LASTEXITCODE -ne 0) { throw "Could not install dotnet-dump." }
    }
    $env:PATH = "$tools;$env:PATH"
}

$process = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Select-Object -First 1
if ($null -eq $process) { throw "No running process '$ProcessName'. Start the API first (week6-run.ps1 -NoWeb)." }
$dump = Join-Path $env:TEMP ("apexpost-api-{0}.dmp" -f $process.Id)
Write-Host ("Process {0} (pid {1}), working set {2:N0} MB" -f $ProcessName, $process.Id, ($process.WorkingSet64 / 1MB)) -ForegroundColor Cyan

$ErrorActionPreference = 'Continue'
& dotnet-dump collect -p $process.Id -o $dump --type Heap
if (-not (Test-Path $dump)) { throw "dotnet-dump did not write $dump." }

function Invoke-Analyze([string[]]$commands) {
    $arguments = @('analyze', $dump)
    foreach ($command in $commands) { $arguments += @('-c', $command) }
    $arguments += @('-c', 'exit')
    return @(& dotnet-dump @arguments 2>&1 | ForEach-Object { "$_" })
}

Write-Host "Analysing (dumpheap -stat, dumpheap -type, gcroot)..." -ForegroundColor Cyan
$stat = Invoke-Analyze @('dumpheap -stat')
$typeStat = Invoke-Analyze @("dumpheap -type $TypeName -stat")
$addresses = Invoke-Analyze @("dumpheap -type $TypeName -short")
# -short prints one address per line (with or without 0x, depending on the SOS version).
$first = $addresses | Where-Object { $_ -match '^\s*(0x)?[0-9a-fA-F]{8,16}\s*$' } | Select-Object -First 1
if ($first) { $first = $first.Trim() }
$root1 = @('(no instance of the type, so nothing to follow)')
if ($first) { $root1 = Invoke-Analyze @("gcroot $first") }
$threads = Invoke-Analyze @('clrthreads')

$header = @(
    "dotnet-dump analysis, $(Get-Date -Format 'yyyy-MM-dd HH:mm')",
    ("Process {0}, pid {1}, working set {2:N0} MB; code {3}" -f $ProcessName, $process.Id, ($process.WorkingSet64 / 1MB), "$(& git -C $root rev-parse --short HEAD)"),
    "The dump file itself was written to %TEMP% and is NOT part of the repository.",
    ''
)
$text = $header
$text += '=== dumpheap -stat (largest types last; the last 30 lines) ==='
$text += @($stat | Select-Object -Last 30)
$text += ''
$text += "=== dumpheap -type $TypeName -stat ==="
$text += @($typeStat | Select-Object -Last 12)
$text += ''
$text += "=== gcroot $first (why this snapshot is still alive) ==="
$text += $root1
$text += ''
$text += '=== clrthreads ==='
$text += @($threads | Select-Object -Last 25)
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $outFile) | Out-Null
$text | Set-Content -Path $outFile -Encoding UTF8

if ($KeepDump) {
    Write-Host "Dump kept at $dump (open it in Visual Studio: File > Open > File). Delete it afterwards; never commit it." -ForegroundColor Yellow
} else {
    Remove-Item $dump -Force
    Write-Host "Dump deleted." -ForegroundColor Green
}
Write-Host "Analysis written to $outFile"
