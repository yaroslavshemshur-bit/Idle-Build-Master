param([string]$BuildDirectory,[string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
$build=[IO.Path]::GetFullPath($BuildDirectory);$evidence=[IO.Path]::GetFullPath($EvidenceDirectory)
[IO.Directory]::CreateDirectory($evidence)|Out-Null
function Snapshot([string]$profile){
    $file=Get-ChildItem -LiteralPath $profile -Filter 'save-*.bin' -File|Sort-Object Name -Descending|Select-Object -First 1
    $envelope=Get-Content -Raw -LiteralPath $file.FullName|ConvertFrom-Json
    $hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($envelope.payloadJson))).ToLowerInvariant()
    if($hash -ne $envelope.payloadChecksum){throw 'Save checksum failed'}
    return $envelope.payloadJson|ConvertFrom-Json
}
function Run([string]$profile,[string]$name,[string]$variant,[bool]$recovery=$false){
    $output=Join-Path $evidence $name;[IO.Directory]::CreateDirectory($output)|Out-Null
    $report=Join-Path $output 'report.json'
    $args=@('--ibm-save-directory',('"{0}"' -f $profile),'--ibm-smoke-report',('"{0}"' -f $report),'-logFile',('"{0}"' -f (Join-Path $output 'Player.log')))
    if($variant){$args+=@('--ibm-enemy-art',$variant)}
    $process=Start-Process -FilePath (Join-Path $build 'IdleBuildMaster.exe') -WorkingDirectory $build -WindowStyle Normal -ArgumentList $args -PassThru
    $deadline=[DateTime]::UtcNow.AddSeconds(45)
    while(!$process.HasExited){Start-Sleep -Milliseconds 300;if([DateTime]::UtcNow -gt $deadline){$process.Kill();throw "Timeout: $name"}}
    $state=Get-Content -Raw -LiteralPath $report|ConvertFrom-Json
    if($state.recoveryRequired -ne $recovery -or $state.sessionReady -eq $recovery -or $state.errorCount -ne 0 -or (!$recovery -and $process.ExitCode -ne 0)){throw "Unexpected persistence result: $report"}
    return $state
}
$profile=Join-Path ([IO.Path]::GetTempPath()) ('IBM-Three-Reload-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($profile)|Out-Null
Copy-Item -LiteralPath (Get-ChildItem -LiteralPath (Join-Path $build 'Seeds/L3-swarm') -Filter 'save-*.bin' -File|Select-Object -First 1).FullName -Destination $profile
$first=Run $profile 'first' 'L3-swarm';$before=Snapshot $profile
$second=Run $profile 'reload' 'L3-swarm';$after=Snapshot $profile
if($before.profileId -ne $after.profileId -or $before.runId -ne $after.runId -or $before.mechanicalHash -ne $after.mechanicalHash -or [long]$after.stateRevision -lt [long]$before.stateRevision){throw 'Reload replaced or rolled back the profile'}
@{profile=$profile;before=$before;after=$after;first=$first;reload=$second}|ConvertTo-Json -Depth 40|Set-Content -LiteralPath (Join-Path $evidence 'reload-state.json') -Encoding utf8
$foreign=Join-Path ([IO.Path]::GetTempPath()) ('IBM-Three-Foreign-'+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($foreign)|Out-Null
$copy=$before|ConvertTo-Json -Depth 40 -Compress|ConvertFrom-Json
$copy.mechanicalHash='foreign-three-enemy-hash'
$payload=$copy|ConvertTo-Json -Depth 40 -Compress
$checksum=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($payload))).ToLowerInvariant()
$file=Join-Path $foreign 'save-00000000000000000001.bin'
@{formatId='IBM.LocalSave.JSON.v1';schemaVersion=7;payloadChecksum=$checksum;payloadJson=$payload}|ConvertTo-Json -Compress|Set-Content -LiteralPath $file -Encoding utf8NoBOM
$hashBefore=(Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
$rejected=Run $foreign 'foreign-hash' '' $true
if((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $hashBefore){throw 'Foreign profile bytes changed'}
if(@(Get-ChildItem -LiteralPath $foreign -Filter 'save-*.bin' -File).Count -ne 1){throw 'Foreign profile was replaced'}
@{profile=$foreign;bytesRetained=$true;replacementCreated=$false;report=$rejected}|ConvertTo-Json -Depth 10|Set-Content -LiteralPath (Join-Path $evidence 'foreign-state.json') -Encoding utf8
Write-Output 'Verified real player reload and foreign-hash byte retention'
