param([Parameter(Mandatory=$true)][string]$ManagedPath)
$ErrorActionPreference = 'Stop'
$endlessRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$managed = (Resolve-Path -LiteralPath $ManagedPath).Path
$output = Join-Path $endlessRoot 'Builds/EndlessCompile'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$source = [Security.SecurityElement]::Escape((Join-Path $endlessRoot 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts'))
$references = foreach ($dll in Get-ChildItem -LiteralPath $managed -Filter 'Unity*.dll') {
    '<Reference Include="' + $dll.BaseName + '"><HintPath>' + [Security.SecurityElement]::Escape($dll.FullName) + '</HintPath></Reference>'
}
if (!$references) { throw 'No Unity assembly references found.' }
$project = '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net9.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems><AllowUnsafeBlocks>true</AllowUnsafeBlocks><DefineConstants>UNITY_STANDALONE_WIN;UNITY_6000_0_OR_NEWER;ENABLE_INPUT_SYSTEM</DefineConstants><NoWarn>CS0618;CS0649</NoWarn></PropertyGroup><ItemGroup><Compile Include="' + $source + '/**/*.cs" />' + ($references -join '') + '</ItemGroup></Project>'
$target = Join-Path $output 'Runtime.csproj'
[IO.File]::WriteAllText($target, $project, [Text.UTF8Encoding]::new($false))
dotnet build $target --nologo --verbosity minimal
if ($LASTEXITCODE -ne 0) { throw 'Runtime compilation failed.' }
