param(
    [Parameter(Mandatory)][ValidateRange(1,3)][int]$Seed,
    [Parameter(Mandatory)][ValidateSet('P013','P020')][string]$Power,
    [Parameter(Mandatory)][ValidateSet('focus','fixed-focus','cap-focus','neutral','single')][string]$Mode,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$config = Get-Content -Raw (Join-Path $PSScriptRoot 'configs/balanced.json') | ConvertFrom-Json -AsHashtable
$config.Seed = $Seed
$config.PowerPriority = @($Power)
if ($Mode -eq 'neutral') { $config.PowerPriority = @() }
if ($Mode -eq 'single') { $config.ActiveSeconds = 3600; $config.CycleSeconds = 86400 }
$staging = Join-Path $root ('Tools/Bots/results/' + [guid]::NewGuid().ToString() + '.json')
$config | ConvertTo-Json | Set-Content $staging -Encoding utf8
$runner = if ($Mode -eq 'focus') { 'Tools/Bots/bin/Debug/net9.0/Bots.dll' } else { 'Tools/Bots/obj/PowerExperiment/bin/Debug/net9.0/Lab.dll' }
 $env:IBM_TEST_HP_FLOOR = '0'
$env:IBM_TEST_CADENCE = '1'
$env:IBM_TEST_P013_CAP = if ($Mode -eq 'cap-focus') { '36' } else { '0' }
$env:IBM_TEST_P020_CAP = if ($Mode -eq 'cap-focus') { '10' } else { '0' }
dotnet (Join-Path $root $runner) --config $staging --out $Output
exit $LASTEXITCODE

