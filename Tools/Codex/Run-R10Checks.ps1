param([ValidateSet('Baseline','Diagnostics')][string]$Group='Baseline', [string[]]$Classes)
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
if(!$Classes){
    $Classes=if($Group -eq 'Diagnostics'){@('R10ContractDiagnostics')}else{
        @('R10OracleTests','R10NumberBaselineTests','R10IntegrationBaselineTests','FoundationTests','StatPurchaseQuoteTests')
    }
}
$evidence=Join-Path $repo "Docs/UI/Verification/R10.1-$Group.json"
$runs=if(Test-Path -LiteralPath $evidence){@(Get-Content -LiteralPath $evidence -Raw | ConvertFrom-Json)}else{@()}
foreach($class in $Classes){
    $explicit=if($Group -eq 'Diagnostics'){'true'}else{'false'}
    $started=(& unity command --project-path $project run_tests --mode EditMode --filter "IBM.Tests.EditMode.$class" --include_explicit $explicit --async_tests true --json | ConvertFrom-Json)
    if(!$started.success -or $started.data.result.success -eq $false){throw "Unable to start $class"}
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
    if($status.summary.total -eq 0){throw "No tests: $class"}
}
# Diagnostic failures remain failures: persist evidence, print each, and return nonzero.
$failed=@($runs | Where-Object {$_.result.summary.failed -gt 0})
foreach($run in $failed){$run.result.results | Where-Object Status -ne Passed | Select-Object FullName,Status,Message | Format-List}
if($failed.Count -gt 0){exit 1}
