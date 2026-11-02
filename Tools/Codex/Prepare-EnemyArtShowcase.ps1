[CmdletBinding()]
param([string]$BuildDirectory)
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (!$BuildDirectory) { $BuildDirectory=Join-Path $repo 'Builds/EnemyArt' }
$build=[IO.Path]::GetFullPath($BuildDirectory)
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$seedPath=(Join-Path $build 'Seeds').Replace('\','/').Replace('"','""')
foreach ($location in 2..4) {
    $evalCode='foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()){var t=a.GetType("IBM.Tests.EditMode.EnemyArtProfiles"); if(t!=null) return t.GetMethod("Export").Invoke(null,new object[]{@"'+$seedPath+'",'+$location+'});} throw new System.Exception("Missing EnemyArtProfiles");'
    $response=unity command --project-path $project eval --code $evalCode --json | ConvertFrom-Json
    if (!$response.success -or !$response.data.result.success) { throw ($response | ConvertTo-Json -Depth 10) }
    foreach ($variant in 'pilot','single','group','boss','action','fast','swarm','armored','elite') {
        $folder=Join-Path $build "Seeds/L$location-$variant"
        if (@(Get-ChildItem -LiteralPath $folder -Filter 'save-*.bin' -File).Count -ne 1) { throw "Missing seed: $folder" }
    }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'View-EnemyArt.ps1'),(Join-Path $PSScriptRoot 'View-EnemyArt.cmd') -Destination $build
Write-Host "27 isolated showcase seeds and launcher ready in $build."
