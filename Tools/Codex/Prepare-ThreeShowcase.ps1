param([string]$BuildDirectory)
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$seeds=Join-Path ([IO.Path]::GetFullPath($BuildDirectory)) 'Seeds'
[IO.Directory]::CreateDirectory($seeds)|Out-Null
foreach($location in 1..4){
    $marker=Join-Path $seeds "export-$location.txt"
    if(Test-Path -LiteralPath $marker){
        if((Get-Content -Raw -LiteralPath $marker) -eq 'OK'){Write-Output "Verified existing export $location";continue}
        throw "Failed existing export: $marker"
    }
    $code='UnityEditor.EditorApplication.delayCall+=()=>{try{foreach(var a in System.AppDomain.CurrentDomain.GetAssemblies()){var t=a.GetType("IBM.Tests.EditMode.EnemyArtProfiles");if(t!=null){t.GetMethod("Export").Invoke(null,new object[]{@"'+$seeds.Replace('"','""')+'",'+$location+'});System.IO.File.WriteAllText(@"'+$marker.Replace('"','""')+'","OK");return;}}throw new System.Exception("Missing factory");}catch(System.Exception ex){System.IO.File.WriteAllText(@"'+$marker.Replace('"','""')+'",ex.ToString());}};return "queued";'
    $reply=unity command --project-path $project eval --code $code --json|ConvertFrom-Json
    if(!$reply.success){throw ($reply|ConvertTo-Json -Depth 15)}
    $deadline=[DateTime]::UtcNow.AddSeconds(40)
    while(!(Test-Path -LiteralPath $marker)){
        Start-Sleep -Milliseconds 300
        if([DateTime]::UtcNow -gt $deadline){throw "Export timeout L$location"}
    }
    $result=Get-Content -Raw -LiteralPath $marker
    if($result -ne 'OK'){throw $result}
    Write-Output "Exported location $location"
}
