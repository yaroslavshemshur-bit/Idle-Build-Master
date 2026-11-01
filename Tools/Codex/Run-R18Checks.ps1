param([string[]]$Classes=@('R18CombatMotionTests','SettingsIntegrationTests','SettingsTests','R16R17CombatLayoutTests','CombatParticipantTests'))
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$evidence=Join-Path $repo 'Docs/Technical/Evidence/R18'
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
$files=@(
 'Scripts/Application/CombatTimeline.cs','Scripts/Application/GameSession.cs',
 'Scripts/Presentation/UI/CombatMotion.cs','Scripts/Presentation/UI/HeroCombatMotion.cs',
 'Scripts/Presentation/UI/HeroScreenPresenter.cs','Scripts/Presentation/UI/HeroScreenCatalog.cs',
 'Scripts/Presentation/UI/CombatComposition.cs','Scripts/Presentation/UI/HeroCombatFeedback.cs',
 'Content/Authoring/Presentation/HeroScreenCatalog.asset','Prefabs/UI/HeroScreen/CombatActor.prefab',
 'Prefabs/UI/HeroScreen/UiRoot.prefab','Resources/CombatParticipant/Sprites/pixel_white.png',
 'Resources/CombatParticipant/Sprites/pixel_white.png.meta','Art/UI/HeroScreen/CharactersAndIcons.png',
 'Art/UI/EnemySprites/enemy_hobgoblin_guard.png','Art/UI/EnemySprites/enemy_goblin_chieftain.png',
 'Art/UI/CombatR18/impact_flash_v1.png','Art/UI/CombatR18/impact_flash_v1.png.meta',
 'Art/UI/CombatR18/sword_crescent_v1.png','Art/UI/CombatR18/sword_crescent_v1.png.meta'
)
foreach($class in $Classes){$files+='Tests/EditMode/'+$class+'.cs'}
$hashes=@{}
foreach($file in ($files | Sort-Object -Unique)){$hashes[$file]=(Get-FileHash -LiteralPath (Join-Path $project ('Assets/Project/'+$file)) -Algorithm SHA256).Hash}
$manifest=@{commit=(& git -C $repo rev-parse HEAD);workingTree=@(& git -C $repo status --short);utc=[DateTime]::UtcNow.ToString('o');sha256=$hashes;mode='EditMode';classes=$Classes}
$manifest | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $evidence 'Manifest.json') -Encoding utf8
$compile=& unity recompile --project-path $project --json
$compile | Set-Content -LiteralPath (Join-Path $evidence 'Compile.json') -Encoding utf8
$compiled=$compile | ConvertFrom-Json
if(!$compiled.success -or $compiled.data.summary.errors -gt 0 -or $compiled.data.compilationFailed){throw 'Compilation failed'}
$summary=@()
foreach($class in $Classes){
 $filter='IBM.Tests.EditMode.'+$class
 # Current CLI binds booleans as switches; literal "true"/"false" can produce HTTP 400.
 # include_explicit defaults to false in the Editor's command schema.
 $started=(& unity command --project-path $project run_tests --mode editor --filter $filter --async_tests --json | ConvertFrom-Json)
 if(!$started.success -or $started.data.result.success -eq $false){throw "Cannot start ${class}: $($started | ConvertTo-Json -Depth 10 -Compress)"}
 $deadline=[DateTime]::UtcNow.AddMinutes(5)
 do {
  Start-Sleep -Seconds 2
  $reply=(& unity command --project-path $project test_status --json | ConvertFrom-Json)
  if(!$reply.success){throw "Cannot poll $class"}
  $status=$reply.data.result
  if($status.status -in @('error','cancelled','no_tests') -or [DateTime]::UtcNow -gt $deadline){throw "Runner stopped: $class"}
 } while($status.status -ne 'completed')
 @{filter=$filter;commit=$manifest.commit;result=$status} | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath (Join-Path $evidence ($class+'.json')) -Encoding utf8
 $summary+=@{filter=$filter;result=$status.summary}
 $summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $evidence 'Summary.json') -Encoding utf8
 Write-Output "$class : $($status.summary | ConvertTo-Json -Compress)"
 if($status.summary.total -eq 0 -or $status.summary.failed -gt 0){
  $status.results | Where-Object Status -eq Failed | Select-Object FullName,Message,StackTrace | Format-List
  throw "Tests failed: $class"
 }
}
