param(
    [string]$Results = 'Tools/Bots/results'
)

$ErrorActionPreference = 'Stop'
$destination = $PSScriptRoot
$rows = foreach ($file in Get-ChildItem (Join-Path $destination 'configs') -Filter '*.json' | Sort-Object Name) {
    $name = $file.BaseName
    $prefix = if ($name -in 'balanced','Strength','Agility','Dexterity','Vitality') { 'week05b-' } else { 'week05-' }
    $report = Get-Content -LiteralPath (Join-Path $Results "$prefix$name/report.json") -Raw | ConvertFrom-Json
    $r = $report.result
    $bosses = @($r.BossClearCounts.psobject.Properties | Where-Object Value -gt 0)
    [pscustomobject]@{
        scenario = $name
        seed = $report.config.Seed
        stop = $r.Stop
        elapsed_h = [Math]::Round($r.VirtualMicroseconds / 3.6e9,2)
        active_min = [Math]::Round(($r.VirtualMicroseconds - $r.IdleMicroseconds) / 6e7,2)
        bosses = $bosses.Count
        resets = $r.Resets
        downed_slices = $r.Deaths
        progress_tier = $r.Final.progressExpTier
        stage_at_stop = $r.Final.stage
        error = ([string]$r.Error -split '\r?\n')[0]
        digest = $report.deterministicDigest
    }
}
$rows | Export-Csv -NoTypeInformation (Join-Path $destination 'Campaigns.csv')
Get-Content -Raw (Join-Path $Results 'nov05-probe.json') | ConvertFrom-Json | ForEach-Object {
    $_ | Select-Object location,build,item,purchases,cleared,seconds,downings,savedAfter,error
} | Export-Csv -NoTypeInformation (Join-Path $destination 'Bosses.csv')
