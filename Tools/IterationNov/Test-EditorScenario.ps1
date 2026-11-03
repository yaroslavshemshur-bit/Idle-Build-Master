param([Parameter(Mandatory)][ValidateSet('Clean','Offline','L5-group','L8-boss')][string]$Scenario)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project = Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$output = Join-Path $repo 'Docs/IterationNov/EditorChecks'
[IO.Directory]::CreateDirectory($output) | Out-Null
function Invoke-Editor([string]$code) {
    $reply = unity command --project-path $project eval --code $code --json | ConvertFrom-Json
    if (!$reply.success -or !$reply.data.result.success) { throw ($reply | ConvertTo-Json -Depth 10) }
    $reply.data.result.result
}
if ((Invoke-Editor 'return UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode.ToString();') -ne 'False') { throw 'Editor is busy in Play.' }
$seed = if ($Scenario -eq 'Clean') { 'null' } else { '"' + $Scenario + '"' }
$start = 'typeof(IBM.Editor.IterationTestWindow).GetMethod("StartScenario",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,new object[]{' + $seed + '}); return "queued";'
try {
    Invoke-Editor $start | Out-Null
    $deadline = [DateTime]::UtcNow.AddSeconds(90)
    do {
        Start-Sleep -Seconds 2
        try { $ready = Invoke-Editor 'var root=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>(); return (UnityEditor.EditorApplication.isPlaying && root!=null && root.Session!=null).ToString();' }
        catch { $ready = 'False' }
    } until ($ready -eq 'True' -or [DateTime]::UtcNow -gt $deadline)
    if ($ready -ne 'True') { throw 'The test session did not start.' }
    $screen = (Join-Path $output ($Scenario + '.png')).Replace('\','/')
    Invoke-Editor 'UnityEditor.EditorWindow.FocusWindowIfItsOpen(System.Type.GetType("UnityEditor.GameView,UnityEditor")); return "focused";' | Out-Null
    Start-Sleep -Seconds 2
    Invoke-Editor ('UnityEngine.ScreenCapture.CaptureScreenshot(@"' + $screen + '");return "queued";') | Out-Null
    Start-Sleep -Seconds 2
    if ($Scenario -eq 'Offline') {
        $claim = 'var root=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>(); var before=root.Session.CaptureAtSafePoint().Account.Advertisements.Offer; var window=UnityEngine.GameObject.Find("ShopOfflineReward"); if(before==null||window==null)throw new System.Exception("Offer not shown on entry"); var button=window.GetComponentsInChildren<UnityEngine.UI.Button>().Single(b=>b.name=="Close"); if(!button.IsInteractable())throw new System.Exception("Claim unavailable");button.onClick.Invoke();var after=root.Session.CaptureAtSafePoint().Account.Advertisements;if(after.Offer!=null||after.PaidSettlementSequence!=before.Sequence||window.activeInHierarchy)throw new System.Exception("Claim did not settle");return "Offline offer displayed and claimed";'
        Invoke-Editor $claim
    } else {
        $expected = switch ($Scenario) { 'Clean' {'location-01'} 'L5-group' {'location-05'} 'L8-boss' {'location-08'} }
        Invoke-Editor ('var state=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>().Session.CaptureAtSafePoint(); var id=state.Run.SelectedStageId.Value;if(!id.StartsWith("' + $expected + '"))throw new System.Exception(id);return id;')
    }
    if (!(Test-Path -LiteralPath $screen) -or (Get-Item -LiteralPath $screen).Length -lt 20000) { throw 'Game view capture missing or blank.' }
} finally {
    unity command --project-path $project editor_stop --json | Out-Null
}
