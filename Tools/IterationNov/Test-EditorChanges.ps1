param([Parameter(Mandatory)][string[]]$Classes)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project = Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$reports = Join-Path $repo 'Docs/IterationNov/EditorChecks'
[IO.Directory]::CreateDirectory($reports) | Out-Null
$failed = 0
foreach ($class in $Classes) {
    if ($class -notmatch '^[A-Za-z][A-Za-z0-9]*$') { throw "Unexpected test class '$class'" }
    $result = unity command --project-path $project run_tests --mode editor --filter "IBM.Tests.EditMode.$class" --include_explicit false --async_tests true --json | ConvertFrom-Json
    if (!$result.success) { throw ($result | ConvertTo-Json -Depth 8) }
    $deadline = [DateTime]::UtcNow.AddMinutes(5)
    do {
        Start-Sleep -Seconds 3
        $response = unity command --project-path $project test_status --json | ConvertFrom-Json
        if (!$response.success) { throw ($response | ConvertTo-Json -Depth 8) }
        $result = $response.data.result
        if ([DateTime]::UtcNow -gt $deadline -or $result.status -in 'error','cancelled','no_tests') { throw "Runner stopped: $class" }
    } until ($result.status -eq 'completed')
    if ($result.summary.total -le 0) { throw "No tests: $class" }
    $errors = @($result.results | Where-Object Status -eq Failed | Select-Object FullName, Message, StackTrace)
    @{summary=$result.summary; failures=$errors} | ConvertTo-Json -Depth 6 | Set-Content -Encoding utf8 -LiteralPath (Join-Path $reports "$class.json")
    $failed += $result.summary.failed
    Write-Output "$class $($result.summary.passed)/$($result.summary.total)"
}
if ($failed) { throw "$failed failed tests" }
