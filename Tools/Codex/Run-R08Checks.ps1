param([string[]]$Classes=@('WorldCommandTests','WorldIntegrationTests','R08WorldCardPrefabTests','LowerWindowLayoutTests','InformationPopupTests'))
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$evidence=Join-Path $repo 'Docs/UI/Verification/R08-Scoped-EditMode.json'
$runs=@()
if(Test-Path -LiteralPath $evidence){$runs=@(Get-Content -LiteralPath $evidence -Raw | ConvertFrom-Json)}
foreach($class in $Classes){
    $started=(& unity command --project-path $project run_tests --mode EditMode --filter "IBM.Tests.EditMode.$class" --async_tests true --json | ConvertFrom-Json)
    if(!$started.success -or $started.data.result.success -eq $false){throw "Unable to start ${class}"}
    $deadline=[DateTime]::UtcNow.AddSeconds(300)
    do {
        Start-Sleep -Seconds 2
        $reply=(& unity command --project-path $project test_status --json | ConvertFrom-Json)
        if(!$reply.success){throw "Unable to poll $class"}
        $status=$reply.data.result
        if($status.status -in @('error','cancelled','no_tests')){throw "Runner stopped: $class"}
        if([DateTime]::UtcNow -gt $deadline){throw "Timed out: $class"}
    } while($status.status -ne 'completed')
    $runs=@($runs | Where-Object class -ne $class)+@(@{class=$class;result=$status})
    $runs | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $evidence -Encoding utf8
    Write-Output "$class : $($status.summary | ConvertTo-Json -Compress)"
    if($status.summary.total -eq 0 -or $status.summary.failed -gt 0){
        $status.results | Where-Object Status -ne Passed | Select-Object FullName,Message | Format-List
        throw "Scoped checks failed: $class"
    }
}
$latest=@{}
foreach($run in $runs){foreach($test in $run.result.results){$latest[$test.FullName]=$test}}
@{runner='Unity Pipeline async EditMode';unique=$latest.Count;passed=@($latest.Values | Where-Object Status -eq Passed).Count;failed=@($latest.Values | Where-Object Status -ne Passed).Count;results=@($latest.Values | Sort-Object FullName)} |
    ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $repo 'Docs/UI/Verification/R08-Final-EditMode.json') -Encoding utf8
