$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$base=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project'
$ui=Join-Path $base 'Art/UI'
$hero=Join-Path $base 'Content/Authoring/Presentation/HeroScreenCatalog.asset'
$world=Join-Path $base 'Content/Authoring/Presentation/WorldScreenCatalog.asset'
$kinds=@('basic','fast','swarm','armored','elite_armored','boss')
$guids=@{}
for($loc=5;$loc -le 8;$loc++) {foreach($kind in $kinds) {
 $stem=('l{0:D2}_{1}' -f $loc,$kind)
 foreach($type in @('body','portrait')) {
  $path=if($type -eq 'body'){Join-Path $ui ('EnemySprites/enemy_'+$stem+'.png.meta')}else{Join-Path $ui ('EnemyPortraits/portrait_'+$stem+'.png.meta')}
  $m=[regex]::Match([IO.File]::ReadAllText($path),'guid: ([0-9a-f]{32})')
  if(!$m.Success){throw "Missing GUID: $path"}
  $guids["$loc.$kind.$type"]=$m.Groups[1].Value
 }
}}
$names=@{
 '5.basic'='Amber Forager';'5.fast'='Fox Raider';'5.swarm'='Amber Beetle';'5.armored'='Bark Guardian';'5.elite_armored'='Antlered Guard';'5.boss'='Amber Keeper';
 '6.basic'='Frost Goblin';'6.fast'='Mountain Hare';'6.swarm'='Snow Imp';'6.armored'='Shield Ram';'6.elite_armored'='Yeti Guard';'6.boss'='Frost Guardian';
 '7.basic'='Lizard Raider';'7.fast'='Fennec Scout';'7.swarm'='Sand Scorpion';'7.armored'='Tortoise Mercenary';'7.elite_armored'='Sunstone Knight';'7.boss'='Sunstone Titan';
 '8.basic'='Skeleton Footman';'8.fast'='Shadow Acolyte';'8.swarm'='Stone Idol';'8.armored'='Bronze Guardian';'8.elite_armored'='Rune Sentinel';'8.boss'='Ruin Sentinel'
}
function Get-ArtRole($id) {
 $loc=[int]([regex]::Match($id,'location-0([5-8])').Groups[1].Value)
 if($id -match '\.slot-\d+\.([a-z-]+)-\d+$'){$role=$Matches[1].Replace('-','_')}else{$role='boss'}
 if($role -notin $kinds){throw "Unknown role: $id"}
 return @($loc,$role)
}
$raw=[IO.File]::ReadAllText($world)
$lines=$raw -split '\r?\n'
$changed=0;$bodyIds=[System.Collections.Generic.List[string]]::new()
for($i=0;$i -lt $lines.Length-1;$i++) {
 if($lines[$i] -match '^  - id: (portrait\.)?(location-0[5-8]\.[^\r\n]+)$') {
  $isPortrait=!!$Matches[1];$id=$Matches[2]
  $pair=Get-ArtRole $id;$loc=$pair[0];$role=$pair[1]
  $type=if($isPortrait){'portrait'}else{'body'}
  $guid=$guids["$loc.$role.$type"]
  if($lines[$i+1] -notmatch '^    sprite: \{fileID: 21300000, guid: [0-9a-f]{32}, type: 3\}$'){throw "Unexpected sprite row after $id"}
  $lines[$i+1]="    sprite: {fileID: 21300000, guid: $guid, type: 3}"
  if(!$isPortrait){$bodyIds.Add($id)}
  $changed++
 }
}
[IO.File]::WriteAllText($world,($lines -join "`r`n"),[Text.UTF8Encoding]::new($false))
$heroText=[IO.File]::ReadAllText($hero)
$entries=[System.Text.StringBuilder]::new()
$added=0
foreach($id in $bodyIds) {
 if($heroText.Contains("  - id: $id`r`n")){continue}
 $pair=Get-ArtRole $id;$loc=$pair[0];$role=$pair[1]
 $guid=$guids["$loc.$role.body"]
 [void]$entries.Append("  - id: $id`r`n    text: $($names["$loc.$role"])`r`n    sprite: {fileID: 21300000, guid: $guid, type: 3}`r`n")
 $added++
}
if($added -gt 0) {
 if(!$heroText.Contains('  actorBounds:')){throw 'Hero insertion point missing'}
 $heroText=$heroText.Replace('  actorBounds:',($entries.ToString()+'  actorBounds:'))
 [IO.File]::WriteAllText($hero,$heroText,[Text.UTF8Encoding]::new($false))
}
Write-Output "World rows bound: $changed; Hero rows added: $added"
