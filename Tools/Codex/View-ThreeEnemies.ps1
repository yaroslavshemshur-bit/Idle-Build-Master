param([ValidateRange(1,4)][int]$Location=3,[ValidateSet('single','pair','group','boss','action','pilot','fast','swarm','armored','elite')][string]$Encounter='swarm')
$ErrorActionPreference='Stop'
$variant="L$Location-$Encounter"
$seed=Join-Path $PSScriptRoot "Seeds/$variant"
$files=@(Get-ChildItem -LiteralPath $seed -Filter 'save-*.bin' -File)
if($files.Count -ne 1){throw "Expected one seed: $seed"}
$profile=Join-Path ([IO.Path]::GetTempPath()) ("IBM-Three-View-"+[Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($profile)|Out-Null
Copy-Item -LiteralPath $files[0].FullName -Destination $profile
Start-Process -FilePath (Join-Path $PSScriptRoot 'IdleBuildMaster.exe') -WorkingDirectory $PSScriptRoot -WindowStyle Normal -ArgumentList @('--ibm-save-directory',('"{0}"' -f $profile),'-logFile',('"{0}"' -f (Join-Path $profile 'Player.log')))
