$ErrorActionPreference='Stop'
$root='Tools/EndlessBalance/results'
$target=@('N07','N31','N44','N66','N68','P001','P002','P003','P009','P013','P015')
$preparations=foreach($seed in 1..3){
 $p=Get-Content -Raw "$root/real-prep-$seed.json"|ConvertFrom-Json
 [ordered]@{seed=$seed;seconds=$p.seconds;rpEarned=$p.rpEarned;initial=$p.initial;final=$p.final;cycles=@($p.resets|ForEach-Object{[ordered]@{number=$_.number;seconds=$_.seconds;at=$_.at;reward=$_.reward;depth=$_.state.depth;powers=$_.state.powers}})}
}
$runs=foreach($mode in @('natural','forced')){foreach($seed in 1..3){
 $r=Get-Content -Raw "$root/real-$mode-$seed.json"|ConvertFrom-Json
 $s=Get-Content -Raw "$root/real-$mode-$seed.json.snapshot.json"|ConvertFrom-Json
 [ordered]@{mode=$mode;seed=$seed;stop=$r.stop;seconds=$r.seconds;downs=$r.downs;earnedExp=$r.earnedExp;saleExp=$r.saleExp;spentExp=$r.spentExp;items=$r.items;equipped=$r.equipped;sold=$r.sold;initial=$r.initial;final=$r.final;targetOwned=@($target|Where-Object {$_ -in $r.final.powers});targetLocked=@($target|Where-Object {$_ -notin $r.final.unlocked});locations=@($r.locations|ForEach-Object{[ordered]@{boss=$_.boss;seconds=$_.seconds;at=$_.at;downs=$_.downs;earned=$_.earned;sales=$_.sales}});waves=$r.waves;blockers=@($r.blockers|ForEach-Object{[ordered]@{at=$_.at;stage=$_.state.stage;depth=$_.state.depth;enemies=$_.enemies}});finalEnemies=@($s.actors|Where-Object {-not $_.isHero}|ForEach-Object{[ordered]@{id=$_.definitionId;hp=$_.hpCoefficient+'e'+$_.hpExponent;maxHp=$_.maxHpCoefficient+'e'+$_.maxHpExponent}})}
}}
[ordered]@{runtimeCommit='21dc4d2';date='2026-11-06';source='save-00000000000000005166.bin';sourceSha256='36092D1F1B1FE763A46AFFCD782AE296C90A43500C00DBE6C90C1D84CE676FCB';sourceUsage='Target power IDs only. No source economy, stats or equipment imported.';targetPowers=$target;preparations=@($preparations);runs=@($runs)}|ConvertTo-Json -Depth 15|Set-Content 'Docs/BalanceWeek/EndlessBotRuns20261106.json'
