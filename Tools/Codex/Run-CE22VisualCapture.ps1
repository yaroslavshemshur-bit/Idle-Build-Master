param([ValidateSet('boss2','boss3','boss4','swarm')][string]$Variant='boss4')
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
function Invoke-Editor([string[]]$Arguments) {
    $r=unity command --project-path $project @Arguments --json | ConvertFrom-Json
    if(!$r.success -or $r.data.result.success -eq $false){throw ($r | ConvertTo-Json -Depth 15)}
    return $r.data.result
}
Invoke-Editor @('eval_file','--file',(Join-Path $PSScriptRoot 'CE22SmokeSetup.cs')) | Out-Null
try {
    $code='foreach(var a in System.AppDomain.CurrentDomain.GetAssemblies()){var t=a.GetType("IBM.Tests.EditMode.CE16ShowcaseProfiles");if(t!=null){var d=(string)t.GetMethod("Create").Invoke(null,new object[]{"'+$Variant+'"});System.Environment.SetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY",d);return d;}}throw new System.Exception("Missing showcase factory");'
    $profile=Invoke-Editor @('eval','--code',$code)
    Invoke-Editor @('editor_play') | Out-Null
    Start-Sleep -Seconds 5
    Invoke-Editor @('editor_focus') | Out-Null
    Invoke-Editor @('eval','--code','UnityEditor.EditorWindow.FocusWindowIfItsOpen(System.Type.GetType("UnityEditor.GameView,UnityEditor")); return "focused";') | Out-Null
    Start-Sleep -Seconds 3
    $destination=(Join-Path $repo "Docs/ContentExpansion/Evidence/CE22/$Variant-final.png").Replace('\','/')
    Invoke-Editor @('eval','--code',('UnityEngine.ScreenCapture.CaptureScreenshot("'+$destination+'"); return "queued";')) | Out-Null
    Start-Sleep -Seconds 2
    $state=Invoke-Editor @('eval_file','--file',(Join-Path $PSScriptRoot 'CE22SmokeInspect.cs'))
    @{variant=$Variant;controlledFixture=$true;profile=$profile;state=$state;screenshot=$destination;utc=[DateTime]::UtcNow.ToString('o')} | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $repo "Docs/ContentExpansion/Evidence/CE22/$Variant-final.json") -Encoding utf8
    Write-Output "$Variant captured: $destination"
}
finally {
    Invoke-Editor @('editor_stop') | Out-Null
    Start-Sleep -Seconds 3
    Invoke-Editor @('eval_file','--file',(Join-Path $PSScriptRoot 'CE22SmokeRestore.cs')) | Out-Null
}
