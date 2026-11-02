param([string[]]$Classes=@('ArchitectureTests','CE04EffectTests','CE05PowerTests','CE06PowerTests','CE07PowerTests','CE08ItemTests','CE08LootTests','CE08TransitionTests','CE09GateTests','CE10GateTests','CE11BossTests','CE11GateTerminalTests','CE11OverkillTests','CE12EffectSaveTests','CE12PersistenceTests','CE12ProductionTests','CE12WorldTests','CE13AchievementTests','CE13CollectionTests','CE13ProgressTests','CE18AEffectFileTests','CE18APersistenceTests','ResetUpgradeIntegrationTests','WorldCommandTests','WorldIntegrationTests'))
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$evidence=Join-Path $repo 'Docs/ContentExpansion/Evidence/CE18A'
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
foreach($class in $Classes){
    $reply=unity command --project-path $project run_tests --mode editor --filter "IBM.Tests.EditMode.$class" --include_explicit false --async_tests true --json | ConvertFrom-Json
    if(!$reply.success){$reply | ConvertTo-Json -Depth 30 | Write-Output;throw "Start failed: $class"}
    $deadline=[DateTime]::UtcNow.AddMinutes(5)
    do {
        Start-Sleep -Seconds 2
        $reply=unity command --project-path $project test_status --json | ConvertFrom-Json
        if(!$reply.success){throw "Poll failed: $class"}
        $result=$reply.data.result
        if($result.status -in @('error','cancelled','no_tests')){throw "Runner stopped: $class"}
        if([DateTime]::UtcNow -gt $deadline){throw "Timeout: $class"}
    }while($result.status -ne 'completed')
    if(@($result.results | Where-Object { !$_.FullName.StartsWith("IBM.Tests.EditMode.$class.") -and !$_.FullName.StartsWith("IBM.Tests.EditMode.$class(") }).Count -gt 0){throw "Runner filter mismatch: $class"}
    @{utc=[DateTime]::UtcNow.ToString('o');filter="IBM.Tests.EditMode.$class";mode='EditMode';includeExplicit=$false;result=$result} | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath (Join-Path $evidence "$class.json") -Encoding utf8
    Write-Output "$class : $($result.summary | ConvertTo-Json -Compress)"
    if($result.summary.total -eq 0 -or $result.summary.failed -gt 0){$result.results | Where-Object Status -eq Failed | Select-Object FullName,Message | Format-List;throw "Failed: $class"}
}
