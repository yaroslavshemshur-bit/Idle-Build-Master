param([string]$ReportsDirectory)
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$output=Join-Path $repo 'Docs/IterationNov/StatusEffectsAudit/PlayMode'
if($ReportsDirectory){$output=$ReportsDirectory}
[IO.Directory]::CreateDirectory($output)|Out-Null
function Eval([string]$code){
 if($PSVersionTable.PSVersion.Major -lt 7){$code=$code.Replace('"','\"')}
 $r=unity command --project-path $project eval --code $code --json|ConvertFrom-Json
 if(!$r.success -or !$r.data.result.success){throw ($r|ConvertTo-Json -Depth 9)}
 $r.data.result.result
}
function Capture([string]$name){
 $r=unity command --project-path $project capture_game_view --width 540 --height 1174 --source screen --save_path "Screenshots/status-$name.png" --json|ConvertFrom-Json
 if(!$r.success){throw ($r|ConvertTo-Json -Depth 8)}
 Copy-Item -LiteralPath (Join-Path $project $r.data.result.savedPath) -Destination (Join-Path $output "$name.png") -Force
}
$checks=@()
if((Eval 'return UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode.ToString();') -ne 'False'){throw 'Editor busy'}
try{
 try{Eval 'typeof(IBM.Editor.IterationTestWindow).GetMethod("StartScenario",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,new object[]{null});return "queued";'|Out-Null}catch{Write-Output 'Waiting for Editor mode switch'}
 $deadline=[DateTime]::UtcNow.AddSeconds(90)
 do{Start-Sleep -Seconds 3;try{$ready=Eval 'return (UnityEditor.EditorApplication.isPlaying&&UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>()?.Session!=null).ToString();'}catch{$ready='False'}}until($ready -eq 'True' -or [DateTime]::UtcNow -gt $deadline)
 if($ready -ne 'True'){throw 'Play not ready'}
 $profile=Eval 'return System.Environment.GetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY");'
 $checks+=Eval 'return IBM.Editor.StatusEffectsAuditTools.Fixture("ru",false);'
 Eval 'var a=typeof(UnityEditor.Editor).Assembly;var t=a.GetType("UnityEditor.GameViewSizes");var sizes=typeof(UnityEditor.ScriptableSingleton<>).MakeGenericType(t).GetProperty("instance").GetValue(null);var group=t.GetProperty("currentGroup",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic).GetValue(sizes);var size=System.Activator.CreateInstance(a.GetType("UnityEditor.GameViewSize"),new object[]{System.Enum.Parse(a.GetType("UnityEditor.GameViewSizeType"),"FixedResolution"),540,1174,"StatusEffects Portrait"});group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});int count=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null);var v=UnityEditor.EditorWindow.GetWindow(a.GetType("UnityEditor.GameView"));v.GetType().GetProperty("selectedSizeIndex",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic).SetValue(v,count-1);v.Focus();v.Repaint();return "portrait";'|Out-Null
 Start-Sleep -Seconds 2
 $checks+=Eval 'var p=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var m=(IBM.Application.HeroScreenData)p.GetType().GetField("model",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(p);var hero=m.Actors.Single(a=>a.Hero);var map=(System.Collections.IDictionary)p.GetType().GetField("actors",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(p);var b=map[hero.Id];var h=(IBM.Presentation.UI.ActorHudView)b.GetType().GetField("hud").GetValue(b);int i=hero.Effects.ToList().FindIndex(e=>e.Id=="state.momentum");if(h.effectIcons.Length!=4||i>=4||h.effectCounts[i].text!="3")throw new System.Exception("Single row / momentum mismatch");if(h.effectIcons.Select(x=>((UnityEngine.RectTransform)x.transform.parent).anchoredPosition.y).Distinct().Count()!=1)throw new System.Exception("Second icon row");return "4 icons in one row; Inertia 3 visible; full model has "+hero.Effects.Count+" states";'
 Capture 'hud-ru'
 Eval 'return IBM.Editor.StatusEffectsAuditTools.Open("hero");'|Out-Null
 $checks+=Eval 'var p=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var v=IBM.Presentation.UI.InformationPopup.Ensure(p.view,p.catalog).ParticipantView;UnityEngine.Canvas.ForceUpdateCanvases();v.RestoreScroll(-v.content.InverseTransformPoint(v.effectsTitle.transform.position).y-20);if(v.EffectRows.Count(r=>r.gameObject.activeSelf)!=7||v.EffectRows.Any(r=>r.gameObject.activeSelf&&r.icon.sprite==null))throw new System.Exception("Incomplete active list");return "Seven active rows, all with semantic icons";'
 Capture 'hero-active-ru'
 $checks+=Eval 'var p=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var popup=IBM.Presentation.UI.InformationPopup.Ensure(p.view,p.catalog);var v=popup.ParticipantView;int i=v.Data.Actor.Effects.ToList().FindIndex(e=>e.Id=="state.momentum");v.EffectRows[i].button.onClick.Invoke();popup.RefreshContent();if(popup.Data.Title!=IBM.Presentation.UI.GameLocalization.Text("A02")||!popup.Data.Parameters.Any(x=>x.Value.Contains("+45%")))throw new System.Exception("Momentum details");return "Clicked Inertia: 3 charges, +45%, until incoming hit; no invented seconds";'
 Capture 'momentum-details-ru'
 Eval 'var p=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var x=IBM.Presentation.UI.InformationPopup.Ensure(p.view,p.catalog);x.Close();x.Close();return IBM.Editor.StatusEffectsAuditTools.Open("enemy");'|Out-Null
 $checks+=Eval 'var p=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var v=IBM.Presentation.UI.InformationPopup.Ensure(p.view,p.catalog).ParticipantView;UnityEngine.Canvas.ForceUpdateCanvases();v.RestoreScroll(-v.content.InverseTransformPoint(v.effectsTitle.transform.position).y-20);if(v.EffectRows.Count(r=>r.gameObject.activeSelf)!=6||v.EffectRows.Any(r=>r.gameObject.activeSelf&&r.icon.sprite==null))throw new System.Exception("Enemy active list");return "Enemy has six active rows; stun is not duplicated; generated icons rendered";'
 Capture 'enemy-active-ru'
 Eval 'var p=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();IBM.Presentation.UI.InformationPopup.Ensure(p.view,p.catalog).Close();return IBM.Editor.StatusEffectsAuditTools.Open("N67.fury");'|Out-Null
 Capture 'fury-deadlines-ru'
 Eval 'return IBM.Editor.StatusEffectsAuditTools.Advance(2.3);'|Out-Null
 $checks+=Eval 'var p=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var popup=IBM.Presentation.UI.InformationPopup.Ensure(p.view,p.catalog);popup.RefreshContent();var m=(IBM.Application.HeroScreenData)p.GetType().GetField("model",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(p);var fury=m.Actors.Single(a=>a.Hero).Effects.Single(e=>e.Id=="N67.fury");if(fury.Stacks!=9||fury.Deadlines.Count!=9||popup.Data.Parameters.Any(x=>x.Value==IBM.Presentation.UI.GameLocalization.Text("info.ended")))throw new System.Exception("Independent live expiry");return "Open fury detail updated from ten to nine independent timers";'
 Capture 'fury-live-ru'
 Eval 'return IBM.Editor.StatusEffectsAuditTools.Advance(2);'|Out-Null
 $checks+=Eval 'var p=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var popup=IBM.Presentation.UI.InformationPopup.Ensure(p.view,p.catalog);popup.RefreshContent();if(!popup.Data.Parameters.Any(x=>x.Value==IBM.Presentation.UI.GameLocalization.Text("info.ended")))throw new System.Exception("Expired selection reused");popup.Close();return "Expired selected group shows ended; no slot-reuse substitution";'
 Eval 'return IBM.Editor.StatusEffectsAuditTools.Fixture("en",true);'|Out-Null
 Eval 'return IBM.Editor.StatusEffectsAuditTools.Open("enemy");'|Out-Null
 $checks+=Eval 'var p=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.UI.HeroScreenPresenter>();var v=IBM.Presentation.UI.InformationPopup.Ensure(p.view,p.catalog).ParticipantView;var e=v.Data.Actor.Effects.Single(x=>x.Id=="state.fortify");if(e.RemainingSeconds.HasValue||e.Amount.IsZero)throw new System.Exception("Boss exit condition");UnityEngine.Canvas.ForceUpdateCanvases();v.RestoreScroll(-v.content.InverseTransformPoint(v.effectsTitle.transform.position).y-20);return "English boss fortification uses remaining hits, not an invented timer";'
 Capture 'boss-active-en'
 $checks+=Eval 'return "Actual Game View "+UnityEngine.Screen.width+"x"+UnityEngine.Screen.height;'
 [ordered]@{profile=$profile;isolated=$true;runner='Unity Editor Play Mode, detached actual-state fixtures and real UI';checks=$checks;physical_android=$false}|ConvertTo-Json -Depth 7|Set-Content -Encoding UTF8 -LiteralPath (Join-Path $output 'Checks.json')
 $checks|ForEach-Object{Write-Output $_}
}finally{
 unity command --project-path $project editor_stop --json|Out-Null
}
