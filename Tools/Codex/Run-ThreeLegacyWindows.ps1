param([string]$BuildDirectory,[string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$build=[IO.Path]::GetFullPath($BuildDirectory);$evidence=[IO.Path]::GetFullPath($EvidenceDirectory)
$ledger=@()
foreach($kind in 'clean','boss','four','five','six','partial-four','partial-five','partial-six','completed'){
    $source=Join-Path $repo "Docs/ThreeEnemyFormation/old-saves/$kind.bin"
    $originalHash=(Get-FileHash -LiteralPath $source).Hash
    $profile=Join-Path ([IO.Path]::GetTempPath()) ("IBM-Three-Legacy-$kind-"+[Guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($profile)|Out-Null
    Copy-Item -LiteralPath $source -Destination (Join-Path $profile 'save-00000000000000000001.bin')
    $output=Join-Path $evidence $kind;[IO.Directory]::CreateDirectory($output)|Out-Null
    $report=Join-Path $output 'report.json'
    $args=@('--ibm-save-directory',('"{0}"' -f $profile),'--ibm-smoke-report',('"{0}"' -f $report),'-logFile',('"{0}"' -f (Join-Path $output 'Player.log')))
    $player=Start-Process -FilePath (Join-Path $build 'IdleBuildMaster.exe') -WorkingDirectory $build -WindowStyle Normal -ArgumentList $args -PassThru
    $deadline=[DateTime]::UtcNow.AddSeconds(45)
    while(!$player.HasExited){Start-Sleep -Milliseconds 300;if([DateTime]::UtcNow -gt $deadline){$player.Kill();throw "Legacy timeout: $kind"}}
    $state=Get-Content -Raw -LiteralPath $report|ConvertFrom-Json
    if($player.ExitCode -ne 0 -or !$state.sessionReady -or $state.recoveryRequired -or $state.errorCount -ne 0){throw "Legacy player rejected $kind : $report"}
    $latest=Get-ChildItem -LiteralPath $profile -Filter 'save-*.bin' -File|Sort-Object Name -Descending|Select-Object -First 1
    $before=(Get-Content -Raw -LiteralPath $source|ConvertFrom-Json).payloadJson|ConvertFrom-Json
    $after=(Get-Content -Raw -LiteralPath $latest.FullName|ConvertFrom-Json).payloadJson|ConvertFrom-Json
    if($after.profileId -ne $before.profileId -or $after.runId -ne $before.runId -or $after.mechanicalHash -ne 'c066f417fcb648bef4a787fd130e172be38765ad76bf7d95ab55b121da5e39f7'){throw "Legacy profile was replaced or not checkpointed: $kind"}
    if((Get-FileHash -LiteralPath $source).Hash -ne $originalHash){throw "Original changed: $kind"}
    $ledger+=@{kind=$kind;profile=$profile;sourceSha256=$originalHash;originalUnchanged=$true;before=$before;after=$after;report=$state}
    $ledger|ConvertTo-Json -Depth 40|Set-Content -LiteralPath (Join-Path $evidence 'states.json') -Encoding utf8
    Write-Output "Verified legacy Windows profile $kind"
}
