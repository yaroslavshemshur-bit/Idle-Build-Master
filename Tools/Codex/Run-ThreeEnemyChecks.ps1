param([string[]]$Classes=@('ThreeEnemyFormationTests','R16R17CombatLayoutTests','CE16PresentationTests','CE12ProductionTests','CE12PersistenceTests','CE13ProgressTests','CE13CollectionTests','CE11OverkillTests','CE11BossTests','WorldCommandTests','ResetUpgradeIntegrationTests'))
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$evidence=Join-Path $repo 'Docs/ThreeEnemyFormation/Verification'
[IO.Directory]::CreateDirectory($evidence)|Out-Null
foreach($class in $Classes){
    for($attempt=0;$attempt -lt 3;$attempt++){
        $reply=unity command --project-path $project run_tests --mode editor --filter "IBM.Tests.EditMode.$class" --include_explicit false --async_tests true --json|ConvertFrom-Json
        if($reply.success){break}
        Start-Sleep -Seconds 2
    }
    if(!$reply.success){throw ($reply|ConvertTo-Json -Depth 15)}
    $deadline=[DateTime]::UtcNow.AddMinutes(5)
    do{
        Start-Sleep -Seconds 2
        $reply=unity command --project-path $project test_status --json|ConvertFrom-Json
        if(!$reply.success){throw ($reply|ConvertTo-Json -Depth 15)}
        $result=$reply.data.result
        if($result.status -in @('error','cancelled','no_tests')){throw "Runner stopped: $class"}
        if([DateTime]::UtcNow -gt $deadline){throw "Timeout: $class"}
    }while($result.status -ne 'completed')
    if(@($result.results|Where-Object{!$_.FullName.StartsWith("IBM.Tests.EditMode.$class.") -and !$_.FullName.StartsWith("IBM.Tests.EditMode.$class(")}).Count -gt 0){throw 'Filter mismatch'}
    $result|ConvertTo-Json -Depth 30|Set-Content -LiteralPath (Join-Path $evidence "$class.json") -Encoding utf8
    Write-Output "$class : $($result.summary|ConvertTo-Json -Compress)"
    if($result.summary.total -eq 0 -or $result.summary.failed -gt 0){$result.results|Where-Object Status -eq Failed|Select-Object FullName,Message|Format-List;throw "Failed: $class"}
}
