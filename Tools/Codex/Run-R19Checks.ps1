param([string[]]$Classes = @('PowersBrowserIntegrationTests','PowerChoiceIntegrationTests','InformationPopupTests'),[switch]$SummarizeOnly)
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$evidence=Join-Path $repo 'Docs/UI/Verification/R19-Scoped-EditMode.json'
$runs=@()
if(Test-Path -LiteralPath $evidence){$runs=@(Get-Content -LiteralPath $evidence -Raw | ConvertFrom-Json) | Where-Object {$_.class -and $_.result.summary.total -gt 0}}
if($SummarizeOnly){$Classes=@()}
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
# Retain raw runs above, including corrected fixture failures; summarize the latest result per test.
$latest=@{}
foreach($run in $runs){
    # A full-class rerun supersedes removed/renamed tests as well as prior method-only results.
    if(!$run.class.Contains('.')){
        $prefix='IBM.Tests.EditMode.'+$run.class+'.'
        foreach($key in @($latest.Keys)){if($key.StartsWith($prefix)){$latest.Remove($key)}}
    }
    foreach($result in $run.result.results){$latest[$result.FullName]=$result}
}
$results=@($latest.Values | Sort-Object FullName)
$effective=@{source='R19-Scoped-EditMode.json';policy='Latest recorded result per FullName';
    summary=@{total=$results.Count;passed=@($results | Where-Object Status -eq Passed).Count;failed=@($results | Where-Object Status -eq Failed).Count};results=$results}
$effective | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath (Join-Path $repo 'Docs/UI/Verification/R19-Effective-EditMode.json') -Encoding utf8
Write-Output ($effective.summary | ConvertTo-Json -Compress)
