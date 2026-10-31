param([ValidateSet('Baseline','Diagnostics')][string]$Group='Baseline', [string[]]$Classes)
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
if(!$Classes){
    $Classes=if($Group -eq 'Diagnostics'){@('R10ContractDiagnostics')}else{
        @('R13ShopTests','R13AdvertisementTests','R12RewardsUiTests','R12RewardsTests','R12RewardsPersistenceTests','ResetConfirmationTests','CollectionsIntegrationTests','HeroStatSeparationTests','R103RewardTests')
    }
}
$evidence=Join-Path $repo "Docs/UI/Verification/R13-$Group.json"
$runs=@()
if(Test-Path -LiteralPath $evidence){$runs=@(Get-Content -LiteralPath $evidence -Raw | ConvertFrom-Json)}
$commit=git -C $repo rev-parse HEAD
$tree=git -C $repo status --short
$sourceRoot=Join-Path $project 'Assets/Project'
$hashes=Get-ChildItem -LiteralPath $sourceRoot -Recurse -File -Filter '*.cs' | Sort-Object FullName | ForEach-Object { $_.FullName.Substring($sourceRoot.Length)+':'+(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
$sha=[Security.Cryptography.SHA256]::Create()
try { $sourceHash=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($hashes -join "`n")))).Replace('-','') } finally {$sha.Dispose()}
foreach($class in $Classes){
    $explicit=if($Group -eq 'Diagnostics'){'true'}else{'false'}
    $started=(& unity command --project-path $project run_tests --mode EditMode --filter "IBM.Tests.EditMode.$class" --include_explicit $explicit --async_tests true --json | ConvertFrom-Json)
    if(!$started.success -or $started.data.result.success -eq $false){throw "Unable to start ${class}: $($started | ConvertTo-Json -Depth 12 -Compress)"}
    $deadline=[DateTime]::UtcNow.AddSeconds(300)
    do {
        Start-Sleep -Seconds 2
        $reply=(& unity command --project-path $project test_status --json | ConvertFrom-Json)
        if(!$reply.success){throw "Unable to poll $class"}
        $status=$reply.data.result
        if($status.status -in @('error','cancelled','no_tests')){throw "Runner stopped: $class"}
        if([DateTime]::UtcNow -gt $deadline){throw "Timed out: $class"}
    } while($status.status -ne 'completed')
    $runs+=@{class=$class;filter="IBM.Tests.EditMode.$class";includeExplicit=($Group -eq 'Diagnostics');commit=$commit;workingTree=$tree;sourceSha256=$sourceHash;utc=[DateTime]::UtcNow.ToString("o");result=$status}
    $runs | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $evidence -Encoding utf8
    Write-Output "$class : $($status.summary | ConvertTo-Json -Compress)"
    if($status.summary.total -eq 0){throw "No tests: $class"}
}
# Diagnostic failures remain failures: persist evidence, print each, and return nonzero.
$latest=@{}
foreach($run in $runs){
    if($run.result.summary.total -eq 0){continue}
    # A later complete class/method filter replaces its earlier cases, including
    # parameter cases removed or renamed in the final source. Keep history separately.
    $filter=$run.filter
    foreach($name in @($latest.Keys)){
        if($name -eq $filter -or $name.StartsWith($filter+'.') -or $name.StartsWith($filter+'(')){$latest.Remove($name)}
    }
    foreach($test in $run.result.results){$latest[$test.FullName]=$test}
}
$failed=@($latest.Values | Where-Object Status -eq Failed)
$failed | Select-Object FullName,Status,Message | Format-List
@{uniqueLatest=$latest.Count;passed=@($latest.Values | Where-Object Status -eq Passed).Count;
    failed=$failed.Count;skipped=@($latest.Values | Where-Object Status -eq Skipped).Count;
    inconclusive=@($latest.Values | Where-Object Status -eq Inconclusive).Count;
    includeExplicit=($Group -eq 'Diagnostics');results=@($latest.Values | Sort-Object FullName)} |
    ConvertTo-Json -Depth 30 | Set-Content -LiteralPath (Join-Path $repo "Docs/UI/Verification/R13-$Group-Latest.json") -Encoding utf8
if($failed.Count -gt 0){exit 1}

