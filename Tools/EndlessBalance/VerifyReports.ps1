param([string]$Results = 'Tools/EndlessBalance/results')
$ErrorActionPreference='Stop'
$target=@('N07','N31','N44','N66','N68','P001','P002','P003','P009','P013','P015')
$checks=0
foreach($seed in 1..3){
 $prep=Get-Content -Raw -LiteralPath "$Results/real-prep-$seed.json" | ConvertFrom-Json
 if($prep.stop -ne 'preparation_complete' -or $prep.final.resets -ne 12){throw "Incomplete preparation $seed"};$checks++
 if([double]$prep.initial.exp -ne 0 -or [double]$prep.initial.rp -ne 0 -or $prep.initial.powers.Count -ne 0){throw "Not a fresh account $seed"};$checks++
 $natural=Get-Content -Raw -LiteralPath "$Results/real-natural-$seed.json" | ConvertFrom-Json
 $forced=Get-Content -Raw -LiteralPath "$Results/real-forced-$seed.json" | ConvertFrom-Json
 foreach($field in @('stage','depth','exp','rp','crystals','resets','upgrades','purchases','gear')){
  if(($natural.initial.$field | ConvertTo-Json -Depth 10 -Compress) -cne ($forced.initial.$field | ConvertTo-Json -Depth 10 -Compress)){throw "Pair $seed differs in $field"};$checks++
 }
 if(($forced.initial.powers -join ',') -cne ($target -join ',') -or ($forced.final.powers -join ',') -cne ($target -join ',')){throw "Wrong forced set $seed"};$checks++
 foreach($r in @($natural,$forced)){
  if($r.error -or $r.stop -ne 'time_limit' -or $r.seconds -lt 86400 -or $r.seconds -ge 86405){throw "Incomplete final run $($r.mode)/$seed"};$checks++
  $income=[double]$r.earnedExp+[double]$r.saleExp
  $error=[double]$r.initial.exp+$income-[double]$r.spentExp-[double]$r.final.exp
  if([math]::Abs($error) -gt [math]::Max(0.001,$income*1e-12)){throw "EXP ledger mismatch $($r.mode)/$seed"};$checks++
  if($r.final.resets -ne 12){throw "Unexpected additional reset"};$checks++
  $snapshot=Get-Content -Raw -LiteralPath "$Results/real-$($r.mode)-$seed.json.snapshot.json" | ConvertFrom-Json
  if(-not $snapshot.autoPush -and $r.control.farmUntil -le 0){throw "Farming without retry timer $($r.mode)/$seed"};$checks++
 }
}
"PASS $checks report invariants: fresh accounts, earned resets, paired non-power parity, exact target set, complete time window, EXP ledger, farm retry."
