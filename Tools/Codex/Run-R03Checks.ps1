param([string[]]$Classes = @('HeroStatSeparationTests','StatPurchaseQuoteTests','EquipmentIntegrationTests','CollectionsIntegrationTests','ResetUpgradeIntegrationTests','CombatParticipantTests','InformationPopupTests','LocalizationAndDisplayTests'))
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$evidence=Join-Path $repo 'Docs/UI/Verification/R03-Scoped-EditMode.json'
$runs=@()
if(Test-Path -LiteralPath $evidence){$runs=@(Get-Content -LiteralPath $evidence -Raw | ConvertFrom-Json) | Where-Object {$_.class -and $_.result.summary.total -gt 0}}
foreach($class in $Classes){
    $started=(& unity command --project-path $project run_tests --mode EditMode --filter "IBM.Tests.EditMode.$class" --async_tests true --json | ConvertFrom-Json)
    if(!$started.success){throw "Unable to start $class"}
    $deadline=[DateTime]::UtcNow.AddSeconds(300)
    do {
        Start-Sleep -Seconds 2
        $status=(& unity command --project-path $project test_status --json | ConvertFrom-Json).data.result
        if([DateTime]::UtcNow -gt $deadline){throw "Timed out: $class"}
    } while($status.status -ne 'completed')
    $runs=@($runs | Where-Object class -ne $class)+@(@{class=$class;result=$status})
    $runs | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $evidence -Encoding utf8
    Write-Output "$class : $($status.summary | ConvertTo-Json -Compress)"
    if($status.summary.total -eq 0 -or $status.summary.failed -gt 0){
        $status.results | Where-Object Status -ne Passed | Format-List FullName,Message,StackTrace
        throw "Checks failed or empty: $class"
    }
}
