param([string[]]$Classes=@('ActiveStateDisplayTests','CombatParticipantTests','ApprovedPowerEngineTests','PowerChoiceIntegrationTests'),[string]$ReportsDirectory)
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$reports=Join-Path $repo 'Docs/IterationNov/StatusEffectsAudit/Tests'
if($ReportsDirectory){$reports=$ReportsDirectory}
[IO.Directory]::CreateDirectory($reports)|Out-Null
$failed=0
foreach($class in $Classes){
 $start=unity command --project-path $project run_tests --mode editor --filter "IBM.Tests.EditMode.$class" --include_explicit false --async_tests true --json|ConvertFrom-Json
 if(!$start.success){throw ($start|ConvertTo-Json -Depth 9)}
 $deadline=[DateTime]::UtcNow.AddMinutes(10)
 do{
  Start-Sleep -Seconds 3
  $response=unity command --project-path $project test_status --json|ConvertFrom-Json
  if(!$response.success){throw ($response|ConvertTo-Json -Depth 9)}
  $result=$response.data.result
  if([DateTime]::UtcNow -gt $deadline -or $result.status -in 'error','cancelled','no_tests'){throw "Runner: $class"}
 }until($result.status -eq 'completed')
 $result|ConvertTo-Json -Depth 10|Set-Content -Encoding UTF8 -LiteralPath (Join-Path $reports "$class.json")
 $failed+=$result.summary.failed
 Write-Output "$class $($result.summary.passed)/$($result.summary.total)"
 if($result.summary.total -le 0){throw "No tests: $class"}
}
if($failed){throw "$failed failed tests"}
