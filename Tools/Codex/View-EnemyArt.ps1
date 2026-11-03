[CmdletBinding()]
param(
    [ValidateRange(1,8)][int]$Location=2,
    [ValidateSet('single','group','boss','pilot','action','fast','swarm','armored','elite')][string]$Encounter='single',
    [string]$BuildDirectory=$PSScriptRoot,
    [string]$CaptureDirectory
)
$ErrorActionPreference='Stop'
$build=(Resolve-Path -LiteralPath $BuildDirectory).Path
$variant="L$Location-$Encounter"
$exe=Join-Path $build 'IdleBuildMaster.exe'
$seed=Join-Path $build "Seeds/$variant"
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing player: $exe" }
$bytes=@(Get-ChildItem -LiteralPath $seed -Filter 'save-*.bin' -File)
if ($bytes.Count -ne 1) { throw "Expected exactly one verified save generation in $seed" }
$profile=Join-Path ([IO.Path]::GetTempPath()) ("IBM-EnemyArt-$variant-"+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($profile) | Out-Null
Copy-Item -LiteralPath $bytes[0].FullName -Destination $profile
$log=Join-Path $profile 'Player.log'
$params=@('--ibm-save-directory',('"{0}"' -f $profile),'-screen-fullscreen','0','-screen-width','540','-screen-height','960')
if ($CaptureDirectory) {
    $output=[IO.Path]::GetFullPath((Join-Path $CaptureDirectory $variant))
    [IO.Directory]::CreateDirectory($output) | Out-Null
    $report=Join-Path $output 'report.json'
    if (Test-Path -LiteralPath $report) { throw "Existing report: $report. Choose a fresh capture directory." }
    $log=Join-Path $output 'Player.log'
    $params+=@('--ibm-smoke-report',('"{0}"' -f $report),'--ibm-enemy-art',$variant)
}
$params+=@('-logFile',('"{0}"' -f $log))
Write-Host "Opening $variant with isolated profile $profile"
$player=Start-Process -FilePath $exe -ArgumentList $params -WorkingDirectory $build -PassThru
if ($CaptureDirectory) {
    if (!$player.WaitForExit(120000)) { $player.Kill(); throw "Player timed out, see $log" }
    if (!(Test-Path -LiteralPath $report)) { throw "No report, see $log" }
    $state=Get-Content -Raw -LiteralPath $report | ConvertFrom-Json
    if ($player.ExitCode -ne 0 -or !$state.sessionReady -or $state.recoveryRequired -or $state.errorCount -ne 0 -or $state.saveDirectory -ne $profile) {
        throw "Enemy art smoke failed, see $report and $log"
    }
    $frames=if ($Encounter -eq 'action') { 'hit','fall' } else { 'battle','world','information' }
    foreach ($frame in $frames) {
        $file=Join-Path $output ($frame+'.png')
        if (!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Item -LiteralPath $file).Length -lt 1000) { throw "Missing frame: $file" }
    }
    Write-Host "Verified $output"
}
