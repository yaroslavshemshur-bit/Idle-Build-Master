param([Parameter(Mandatory)][string]$Code)
$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$response=unity command --project-path $project eval --code $Code --json | ConvertFrom-Json
if(!$response.success -or !$response.data.result.success){throw ($response | ConvertTo-Json -Depth 10)}
$response.data.result.result
