$ErrorActionPreference='Stop'
$repo=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$output=Join-Path $repo 'Builds/November07Compile'
[IO.Directory]::CreateDirectory($output)|Out-Null
# Read the existing owner's IDE references only to locate installed Unity API DLLs.
# Do not open/import this worktree in the active Unity Editor.
$mainRepo=[IO.Path]::GetFullPath((Join-Path $repo '../../..'))
$referenceProject=Join-Path $mainRepo 'Unity Project [Idle build master]/IdleRPGBuildMaster/IBM.Presentation.csproj'
[xml]$referenceXml=Get-Content -LiteralPath $referenceProject
$references=@($referenceXml.Project.ItemGroup.Reference|Where-Object{$_.HintPath -and (Test-Path -LiteralPath $_.HintPath) -and ($_.Include -match '^Unity' -or $_.Include -eq 'netstandard')})
$items=foreach($reference in $references){'<Reference Include="'+[Security.SecurityElement]::Escape($reference.Include)+'"><HintPath>'+[Security.SecurityElement]::Escape($reference.HintPath)+'</HintPath></Reference>'}
$source=[Security.SecurityElement]::Escape((Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts').Replace('\','/'))
$project='<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net9.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems><Nullable>disable</Nullable><NoWarn>0649;0414</NoWarn></PropertyGroup><ItemGroup><Compile Include="'+$source+'/**/*.cs" Exclude="'+$source+'/**/Editor/**/*.cs" />'+($items -join '')+'</ItemGroup></Project>'
$target=Join-Path $output 'Runtime.csproj'
[IO.File]::WriteAllText($target,$project)
dotnet build $target --nologo --verbosity minimal
exit $LASTEXITCODE
