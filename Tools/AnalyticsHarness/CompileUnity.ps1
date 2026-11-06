$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project=Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$output=Join-Path $PSScriptRoot 'artifacts/compile'
New-Item -ItemType Directory -Path $output -Force | Out-Null
# Existing IDE references are read only to locate the installed Unity API assemblies.
# Generated source projects and Library contents are never modified.
[xml]$ide=Get-Content -LiteralPath (Join-Path $project 'IBM.Presentation.csproj')
$references=@($ide.Project.ItemGroup.Reference | Where-Object {$_.HintPath -and (Test-Path -LiteralPath $_.HintPath) -and ($_.Include -match '^Unity' -or $_.Include -eq 'netstandard')})
$items=foreach($reference in $references){'<Reference Include="'+[Security.SecurityElement]::Escape($reference.Include)+'"><HintPath>'+[Security.SecurityElement]::Escape($reference.HintPath)+'</HintPath></Reference>'}
$sources=[Security.SecurityElement]::Escape((Join-Path $project 'Assets/Project/Scripts').Replace('\','/'))
$xml='<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net9.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems><Nullable>disable</Nullable><NoWarn>0649;0414</NoWarn></PropertyGroup><ItemGroup><Compile Include="'+$sources+'/**/*.cs" Exclude="'+$sources+'/**/Editor/**/*.cs" />'+($items -join [Environment]::NewLine)+'</ItemGroup></Project>'
$path=Join-Path $output 'UnityRuntimeCompile.csproj'
[IO.File]::WriteAllText($path,$xml)
$buildOutput=& dotnet build $path --nologo --verbosity minimal 2>&1
$compileExit=$LASTEXITCODE
$buildOutput | Write-Output
$buildText=$buildOutput -join [Environment]::NewLine
$errorMatches=[regex]::Matches($buildText,'(\d+)\s+Error\(s\)')
$warningMatches=[regex]::Matches($buildText,'(\d+)\s+Warning\(s\)')
$errors=if($errorMatches.Count -gt 0){[int]$errorMatches[$errorMatches.Count-1].Groups[1].Value}else{$null}
$warnings=if($warningMatches.Count -gt 0){[int]$warningMatches[$warningMatches.Count-1].Groups[1].Value}else{$null}
$report=[ordered]@{runner='dotnet build isolated UnityRuntimeCompile.csproj';exit_code=$compileExit;errors=$errors;warnings=$warnings;suppressed_unity_serialization_warnings=@('CS0649','CS0414');scope='Assets/Project/Scripts runtime sources except Editor; installed Unity 6000.6.5f1 API references';unity_build=$false;unity_editor_tests='NOT_RUN: STATUS_NO_INSTANCES';play_mode='NOT_RUN';device_checks='NOT_RUN';android_performance='NOT_VERIFIED'}
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'artifacts/compile-result.json'),($report | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'artifacts/compile-result.txt'),$buildText,[Text.UTF8Encoding]::new($false))
exit $compileExit
