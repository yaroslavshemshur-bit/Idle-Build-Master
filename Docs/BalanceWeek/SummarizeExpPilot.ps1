param([string]$Results = 'Tools/Bots/results')
$ErrorActionPreference = 'Stop'
$rows = foreach ($mode in 'neutral','linear-exp','soft-exp') {
    foreach ($seed in 1..3) {
        $file = Join-Path $Results "$mode-$seed/report.json"
        $r = (Get-Content -LiteralPath $file -Raw | ConvertFrom-Json).result
        $unlocked = @($r.Milestones.psobject.Properties | Where-Object Name -like 'power-eligible:*')
        $owned = @($r.Milestones.psobject.Properties | Where-Object Name -like 'power-owned:*')
        [pscustomobject]@{
            mode = $mode; seed = $seed; stop = $r.Stop
            depth = 10 * $r.Final.progressExpTier
            bosses = @($r.BossClearCounts.psobject.Properties | Where-Object Value -gt 0).Count
            pool_d1 = @($unlocked | Where-Object Value -lt 86400000000).Count
            distinct_owned_d1 = @($owned | Where-Object Value -lt 86400000000).Count
            pool_d7 = $unlocked.Count; last_run_powers = $r.Final.ownedPowers.Count
            last_run_stat_levels = ($r.FinalSnapshot.purchasedStats.value | Measure-Object -Sum).Sum
            account_exp_level = ($r.FinalSnapshot.resetUpgrades | Where-Object id -eq exp).value
        }
    }
}
$rows | Export-Csv -NoTypeInformation (Join-Path $PSScriptRoot 'ExpCurvePilot.csv')

