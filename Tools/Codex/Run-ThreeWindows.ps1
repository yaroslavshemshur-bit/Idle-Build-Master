param([string]$BuildDirectory,[string]$EvidenceDirectory,[int[]]$Locations=@(1,2,3,4),[string[]]$Kinds=@('single','pair','group','boss','action'),[string]$Size)
$ErrorActionPreference='Stop'
$build=[IO.Path]::GetFullPath($BuildDirectory)
$evidence=[IO.Path]::GetFullPath($EvidenceDirectory)
foreach($location in $Locations){foreach($kind in $Kinds){
    $variant="L$location-$kind"
    $seed=Join-Path $build "Seeds/$variant"
    $files=@(Get-ChildItem -LiteralPath $seed -Filter 'save-*.bin' -File)
    if($files.Count -ne 1){throw "Expected one seed in $seed"}
    $profile=Join-Path ([IO.Path]::GetTempPath()) ("IBM-Three-$variant-"+[Guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($profile)|Out-Null
    Copy-Item -LiteralPath $files[0].FullName -Destination $profile
    $output=Join-Path $evidence $variant
    [IO.Directory]::CreateDirectory($output)|Out-Null
    $report=Join-Path $output 'report.json'
    if(Test-Path -LiteralPath $report){throw "Report already exists: $report"}
    $args=@('--ibm-save-directory',('"{0}"' -f $profile),'--ibm-smoke-report',('"{0}"' -f $report),'--ibm-enemy-art',$variant,'-screen-fullscreen','0','-logFile',('"{0}"' -f (Join-Path $output 'Player.log')))
    if($Size){$args+=@('--ibm-smoke-size',$Size)}
    # Visible rendering is required for the requested real battle frames; hidden
    # Unity windows returned black textures on this machine.
    $player=Start-Process -FilePath (Join-Path $build 'IdleBuildMaster.exe') -ArgumentList $args -WorkingDirectory $build -WindowStyle Normal -PassThru
    $deadline=[DateTime]::UtcNow.AddSeconds(45)
    while(!$player.HasExited){Start-Sleep -Milliseconds 300;if([DateTime]::UtcNow -gt $deadline){$player.Kill();throw "Player timeout: $variant"}}
    if(!(Test-Path -LiteralPath $report)){throw "No report: $variant"}
    $state=Get-Content -Raw -LiteralPath $report|ConvertFrom-Json
    if($player.ExitCode -ne 0 -or !$state.sessionReady -or $state.recoveryRequired -or $state.errorCount -ne 0 -or $state.saveDirectory -ne $profile){throw "Player failed: $report"}
    foreach($frame in $(if($kind -eq 'action'){@('hit','fall')}else{@('battle','information','world')})){
        $framePath=Join-Path $output "$frame.png"
        if(!(Test-Path -LiteralPath $framePath) -or (Get-Item -LiteralPath $framePath).Length -lt 20000){throw "Missing or blank $variant/$frame"}
    }
    Write-Output "Verified $variant $profile"
}}
