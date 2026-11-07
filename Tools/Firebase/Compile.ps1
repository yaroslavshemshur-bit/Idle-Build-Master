$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$project = Join-Path $repo 'Unity Project [Idle build master]/IdleRPGBuildMaster'
$output = Join-Path $PSScriptRoot 'artifacts/compile'
New-Item -ItemType Directory -Path $output -Force | Out-Null
[xml]$ide = Get-Content -LiteralPath (Join-Path $project 'IBM.Presentation.csproj')
$references = @($ide.Project.ItemGroup.Reference | Where-Object { $_.HintPath -and (Test-Path -LiteralPath $_.HintPath) -and ($_.Include -match '^Unity' -or $_.Include -eq 'netstandard') })
$items = foreach ($reference in $references) {
    '<Reference Include="' + [Security.SecurityElement]::Escape($reference.Include) + '"><HintPath>' + [Security.SecurityElement]::Escape($reference.HintPath) + '</HintPath></Reference>'
}
foreach ($dll in Get-ChildItem -LiteralPath (Join-Path $project 'Assets/Firebase/Plugins') -Filter '*.dll') {
    $items += '<Reference Include="' + $dll.BaseName + '"><HintPath>' + [Security.SecurityElement]::Escape($dll.FullName) + '</HintPath></Reference>'
}
$sources = [Security.SecurityElement]::Escape((Join-Path $project 'Assets/Project/Scripts').Replace('\', '/'))
foreach ($variant in @('Editor', 'Android')) {
    $defines = if ($variant -eq 'Android') { 'IBM_FIREBASE;UNITY_ANDROID' } else { 'IBM_FIREBASE' }
    $xml = '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net9.0</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems><Nullable>disable</Nullable><NoWarn>0649;0414</NoWarn><DefineConstants>' + $defines + '</DefineConstants></PropertyGroup><ItemGroup><Compile Include="' + $sources + '/**/*.cs" Exclude="' + $sources + '/**/Editor/**/*.cs" />' + ($items -join [Environment]::NewLine) + '</ItemGroup></Project>'
    $path = Join-Path $output ($variant + '.csproj')
    [IO.File]::WriteAllText($path, $xml)
    & dotnet build $path --nologo --verbosity minimal 2>&1 | Tee-Object -FilePath (Join-Path $output ($variant + '.txt'))
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
