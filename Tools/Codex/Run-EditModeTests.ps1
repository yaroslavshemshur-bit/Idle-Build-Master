param(
    [string]$Filter,
    [ValidateRange(1, 240)][int]$TimeoutMinutes = 60
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project = Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$label = if ($Filter) { $Filter } else { 'all EditMode tests' }
$reports = Join-Path $repo 'TestResults'
New-Item -ItemType Directory -Path $reports -Force | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$report = Join-Path $reports "EditMode-$stamp.txt"
$details = Join-Path $reports "EditMode-$stamp.json"
trap {
    @("Unity EditMode | $label", $_.ToString()) |
        Set-Content -LiteralPath $report -Encoding UTF8
    Write-Host $_.ToString()
    Write-Host "Report to share: $report"
    exit 1
}

$unity = (Get-Command unity.exe -ErrorAction SilentlyContinue).Source
if (!$unity) { throw 'Unity CLI (unity.exe) must be on PATH.' }

function Invoke-UnityCommand([string[]]$CommandArguments) {
    $output = & $unity command --project-path $project --result-only @CommandArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Unity command failed. Open this project in Unity and check the Console.`n$($output -join [Environment]::NewLine)"
    }
    $reply = $output | ConvertFrom-Json
    if ($reply.success -eq $false) {
        throw "Unity command failed: $($reply | ConvertTo-Json -Depth 8 -Compress)"
    }
    return $reply
}

$editor = Invoke-UnityCommand @('editor_status')
if ($editor.playMode -ne 'stopped') { throw 'Stop Play Mode before running checks.' }
if ((Invoke-UnityCommand @('test_status')).status -eq 'running') {
    throw 'Unity is already running tests. Wait for that run to finish.'
}

$deadline = [DateTime]::UtcNow.AddMinutes($TimeoutMinutes)
$compile = Invoke-UnityCommand @('recompile')
while ($compile.status -in @('compiling', 'running', 'queued', 'started', 'pending')) {
    Start-Sleep -Seconds 2
    if ([DateTime]::UtcNow -ge $deadline) { throw 'Timed out waiting for Unity compilation.' }
    $compile = Invoke-UnityCommand @('recompile_status')
}
if ($compile.failed -or $compile.compilationFailed -or $compile.status -notin @('completed', 'up_to_date')) {
    throw "Compilation status: $($compile | ConvertTo-Json -Depth 8 -Compress)"
}

$testArguments = @('run_tests', '--mode', 'editor', '--include_explicit', 'false', '--async_tests', 'true')
if ($Filter) { $testArguments += @('--filter', $Filter) }
Write-Host "Running $label in Unity..."
Invoke-UnityCommand $testArguments | Out-Null

do {
    Start-Sleep -Seconds 4
    $result = Invoke-UnityCommand @('test_status')
    if ([DateTime]::UtcNow -ge $deadline -and $result.status -eq 'running') {
        throw 'Timed out waiting for tests. Unity may still be running them.'
    }
} while ($result.status -eq 'running')

$result | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $details -Encoding UTF8

$summary = $result.summary
$lines = @(
    "Unity $($editor.unityVersion) | $label"
    "Runner status: $($result.status)"
    "Total $($summary.total), passed $($summary.passed), failed $($summary.failed), skipped $($summary.skipped), inconclusive $($summary.inconclusive)"
    "Detailed results: $([IO.Path]::GetFileName($details))"
)
foreach ($test in $result.results | Where-Object Status -in @('Failed', 'Inconclusive')) {
    $firstFrame = ($test.StackTrace -split '\r?\n')[0]
    $lines += '', "$($test.Status) $($test.FullName)", $test.Message, $firstFrame
}
$lines | Set-Content -LiteralPath $report -Encoding UTF8
$lines[0..3] | Write-Host
Write-Host "Report to share: $report"
if ($result.status -ne 'completed' -or !$summary.total -or $summary.failed -or $summary.inconclusive) {
    exit 1
}
