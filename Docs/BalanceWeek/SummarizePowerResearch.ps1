param([string]$Results = 'Tools/Bots/results')
$ErrorActionPreference = 'Stop'
function ActiveSeconds([double]$us) {
    $seconds = $us / 1e6
    return ([math]::Floor($seconds / 28800) * 1200 + [math]::Min(1200, $seconds % 28800))
}
function Day($time) { if ($null -ne $time) { return 1 + [int][math]::Floor($time / 86400000000) } }
function Minutes($time) { if ($null -ne $time) { return [math]::Round((ActiveSeconds $time)/60,1) } }
$campaigns = foreach ($mode in 'focus','fixed-focus','cap-focus') {
    foreach ($seed in 1..3) { foreach ($power in 'P013','P020') {
        $dir = Join-Path $Results "$mode-$seed-$power"
        $r = (Get-Content -Raw -LiteralPath (Join-Path $dir 'report.json') | ConvertFrom-Json).result
        $unlock = $r.Milestones."power-eligible:$power"
        $offer = $r.Milestones."power-offered:$power"
        $pick = $r.Milestones."power-owned:$power"
        $gain = $null
        if ($null -ne $pick -and (ActiveSeconds $r.VirtualMicroseconds) -ge (ActiveSeconds $pick) + 900) {
            $a = @($r.StageSamples | Where-Object time -le $pick | Measure-Object highestDepth -Maximum)[0].Maximum
            $b = @($r.StageSamples | Where-Object { (ActiveSeconds $_.time) -le (ActiveSeconds $pick) + 900 } | Measure-Object highestDepth -Maximum)[0].Maximum
            $gain = [int]$b - [int]$a
        }
        [pscustomobject]@{mode=$mode; seed=$seed; priority=$power; stop=$r.Stop; active_min=Minutes $r.VirtualMicroseconds;
            unlock_day=Day $unlock; unlock_active_min=Minutes $unlock; offer_day=Day $offer; offer_active_min=Minutes $offer;
            pick_day=Day $pick; record_gain_next_15_active_min=$gain; tier=$r.Final.progressExpTier;
            bosses=@($r.BossClearCounts.psobject.Properties|Where-Object Value -gt 0).Count; error=([string]$r.Error -split '\r?\n')[0]}
    }}
}
$campaigns | Export-Csv -NoTypeInformation (Join-Path $PSScriptRoot 'OfferCampaigns.csv')
$traces = Get-Content -Raw -LiteralPath (Join-Path $Results 'trace-nov.json') | ConvertFrom-Json
$traces | Export-Csv -NoTypeInformation (Join-Path $PSScriptRoot 'PowerTrace.csv')
$cases = foreach ($variant in 'base','low','mid','high','fit','light','bridge','slow','fast','floor1','floor3','floor4','floor45','floor5','floor8') {
    foreach ($row in Import-Csv (Join-Path $Results "tune-$variant.csv")) {
        $row | Select-Object @{n='variant';e={$variant}},*
    }
}
$cases | Export-Csv -NoTypeInformation (Join-Path $PSScriptRoot 'StackTrials.csv')

