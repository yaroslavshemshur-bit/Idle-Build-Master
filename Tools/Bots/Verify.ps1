param([string]$OutputRoot)
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if(!$OutputRoot){$OutputRoot=Join-Path $PSScriptRoot ('results/ce17-verify-'+[Guid]::NewGuid().ToString('N'))}
if(Test-Path -LiteralPath $OutputRoot){throw 'Verification output already exists'}
New-Item -ItemType Directory -Path $OutputRoot | Out-Null
dotnet build (Join-Path $PSScriptRoot 'Bots.csproj') --nologo --verbosity minimal | Tee-Object -FilePath (Join-Path $OutputRoot 'build.txt')
if($LASTEXITCODE -ne 0){throw 'Build failed'}
$dll=Join-Path $PSScriptRoot 'bin/Debug/net9.0/Bots.dll'
& dotnet $dll check | Tee-Object -FilePath (Join-Path $OutputRoot 'checks.txt')
if($LASTEXITCODE -ne 0){throw 'Adapter/oracle checks failed'}
$config=Join-Path $PSScriptRoot 'ce17-smoke.json'
& dotnet $dll --config $config --out (Join-Path $OutputRoot 'smoke')
if($LASTEXITCODE -ne 0){throw 'Bounded smoke failed'}
$report=Join-Path $OutputRoot 'smoke/report.json'
$first=Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
& dotnet $dll --config $config --out (Join-Path $OutputRoot 'repeat') --expect-source $first.provenance.sourceHash --expect-content $first.contentHash --expect-balance $first.balanceHash
if($LASTEXITCODE -ne 0){throw 'Replay/provenance check failed'}
$repeat=Get-Content -LiteralPath (Join-Path $OutputRoot 'repeat/report.json') -Raw | ConvertFrom-Json
if($first.deterministicDigest -ne $repeat.deterministicDigest){throw 'Process replay mismatch'}
if($first.result.VirtualMicroseconds -ne 246000000 -or $first.result.Services.offlineSettlements -ne 2 -or $first.result.Services.dailyClaims -ne 1){throw 'Smoke activity/time adapter mismatch'}
if($first.result.Final.rewardActiveTicks -ne '60000000'){throw 'Active-window boundary lost or credited offline time'}
$before=(Get-FileHash -LiteralPath $report -Algorithm SHA256).Hash
& dotnet $dll --config $config --out (Join-Path $OutputRoot 'smoke') 2>&1 | Set-Content -LiteralPath (Join-Path $OutputRoot 'collision.txt')
if($LASTEXITCODE -ne 1 -or (Get-FileHash -LiteralPath $report -Algorithm SHA256).Hash -ne $before){throw 'Existing result overwritten'}
$refused=Join-Path $OutputRoot 'refused-source'
& dotnet $dll --config $config --out $refused --expect-source ('0'*64) 2>&1 | Set-Content -LiteralPath (Join-Path $OutputRoot 'source-refusal.txt')
if($LASTEXITCODE -ne 1 -or (Test-Path -LiteralPath $refused)){throw 'Source mismatch was not rejected before simulation/output'}
$deadline=Join-Path $OutputRoot 'deadline.json'
'{"WallSeconds":0.001,"VirtualSeconds":3}' | Set-Content -LiteralPath $deadline -Encoding utf8
& dotnet $dll --config $deadline --out (Join-Path $OutputRoot 'deadline')
if($LASTEXITCODE -ne 2){throw 'Deadline exit status mismatch'}
$partial=Get-Content -LiteralPath (Join-Path $OutputRoot 'deadline/report.json') -Raw | ConvertFrom-Json
if($partial.result.Stop -ne 'wall_limit'){throw 'Deadline partial report missing'}
& dotnet $dll summarize $report (Join-Path $OutputRoot 'repeat/report.json') | Set-Content -LiteralPath (Join-Path $OutputRoot 'summary.txt')
if($LASTEXITCODE -ne 0){throw 'Aggregation failed'}
& python -B (Join-Path $PSScriptRoot 'verify_summary.py') | Tee-Object -FilePath (Join-Path $OutputRoot 'summary-checks.txt')
if($LASTEXITCODE -ne 0){throw 'Summary regressions failed'}
'Process checks: deterministic/provenance replay, real offline/time windows, immutable destination, source refusal, watchdog and aggregation: 6/6 passed.' | Tee-Object -FilePath (Join-Path $OutputRoot 'process-checks.txt')
Write-Output "Evidence: $OutputRoot"
