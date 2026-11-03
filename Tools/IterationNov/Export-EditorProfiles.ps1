param([Parameter(Mandatory)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project = Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$folder = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $folder) { throw "Choose a new output directory: $folder" }
$seeds = $folder.Replace('\','/').Replace('"','""')
foreach ($location in 5..8) {
    $code = 'foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()){var t=a.GetType("IBM.Tests.EditMode.EnemyArtProfiles"); if(t!=null) return t.GetMethod("Export").Invoke(null,new object[]{@"' + $seeds + '",' + $location + '});} throw new System.Exception("Missing EnemyArtProfiles");'
    $response = unity command --project-path $project eval --code $code --json | ConvertFrom-Json
    if (!$response.success -or !$response.data.result.success) { throw ($response | ConvertTo-Json -Depth 12) }
    foreach ($encounter in 'group','boss') {
        $source = Join-Path $folder "L$location-$encounter"
        if (@(Get-ChildItem -LiteralPath $source -File -Filter 'save-*.bin').Count -ne 1) { throw "Invalid seed: $source" }
    }
}
$code = 'foreach(var a in System.AppDomain.CurrentDomain.GetAssemblies()){var t=a.GetType("IBM.Tests.EditMode.OfflineRewardProfiles");if(t!=null)return t.GetMethod("Export").Invoke(null,new object[]{@"' + $seeds + '/Offline"});}throw new System.Exception("Missing OfflineRewardProfiles");'
$response = unity command --project-path $project eval --code $code --json | ConvertFrom-Json
if (!$response.success -or !$response.data.result.success) { throw ($response | ConvertTo-Json -Depth 12) }
