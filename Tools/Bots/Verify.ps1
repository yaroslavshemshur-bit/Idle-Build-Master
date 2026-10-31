param([string]$OutputRoot)
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (!$OutputRoot) { $OutputRoot = Join-Path $PSScriptRoot ('results/verify-' + [Guid]::NewGuid().ToString('N')) }
if (Test-Path -LiteralPath $OutputRoot) { throw 'Verification output already exists' }
New-Item -ItemType Directory -Path $OutputRoot | Out-Null
$project = Join-Path $PSScriptRoot 'Bots.csproj'
dotnet build $project --nologo --verbosity minimal
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$dll = Join-Path $PSScriptRoot 'bin/Debug/net9.0/Bots.dll'
$checks = & dotnet $dll check
$checks | Set-Content -LiteralPath (Join-Path $OutputRoot 'checks.txt') -Encoding utf8
$checks | Write-Output
if ($LASTEXITCODE -ne 0) { throw 'Infrastructure checks failed' }
$reports = @()
foreach ($strategy in @('balanced', 'specialist', 'saver', 'balanced-repeat')) {
    $profile = if ($strategy -eq 'balanced-repeat') { 'balanced' } else { $strategy }
    $destination = Join-Path $OutputRoot $strategy
    & dotnet $dll --config (Join-Path $PSScriptRoot ($profile + '.json')) --out $destination
    if ($LASTEXITCODE -ne 0) { throw "Smoke failed: $strategy" }
    $reports += Join-Path $destination 'report.json'
}
$first = Get-Content -LiteralPath $reports[0] -Raw | ConvertFrom-Json
$repeat = Get-Content -LiteralPath $reports[3] -Raw | ConvertFrom-Json
if ($first.deterministicDigest -ne $repeat.deterministicDigest) { throw 'Process-to-process replay mismatch' }
if ($first.result.Resets -lt 1) { throw 'Balanced smoke did not exercise reset' }
& dotnet $dll --config (Join-Path $PSScriptRoot 'balanced.json') --out (Join-Path $OutputRoot 'balanced') 2>&1 | Out-Null
if ($LASTEXITCODE -ne 1) { throw 'Existing result directory was not rejected' }
$unchanged = Get-Content -LiteralPath $reports[0] -Raw | ConvertFrom-Json
if ($unchanged.deterministicDigest -ne $first.deterministicDigest) { throw 'Existing result overwritten' }
$deadlineConfig = Join-Path $OutputRoot 'deadline.json'
'{"WallSeconds":0.001,"VirtualSeconds":900}' | Set-Content -LiteralPath $deadlineConfig -Encoding utf8
& dotnet $dll --config $deadlineConfig --out (Join-Path $OutputRoot 'deadline')
if ($LASTEXITCODE -ne 2) { throw 'Deadline exit status mismatch' }
$partial = Get-Content -LiteralPath (Join-Path $OutputRoot 'deadline/report.json') -Raw | ConvertFrom-Json
if ($partial.result.Stop -ne 'wall_limit') { throw 'Deadline partial report missing' }
$summary = & dotnet $dll summarize @($reports[0..2])
if ($LASTEXITCODE -ne 0) { throw 'Aggregation failed' }
$summary | Set-Content -LiteralPath (Join-Path $OutputRoot 'summary.txt') -Encoding utf8
$summary | Write-Output
"Process checks: replay, real reset, overwrite refusal, deadline partial report, aggregation: 5/5 passed." | Tee-Object -FilePath (Join-Path $OutputRoot 'process-checks.txt')
Write-Output "Evidence: $OutputRoot"
