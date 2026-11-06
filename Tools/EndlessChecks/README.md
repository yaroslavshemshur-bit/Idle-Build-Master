# Endless technical checks

Run from the repository root:

```powershell
dotnet run --project Tools/EndlessChecks/EndlessChecks.csproj
```

Loads the production YAML through the existing asset reader and compiles the real Domain/Application sources. Includes bounded one-action combat fixtures, not bot playthroughs or balance calibration. Does not read or modify user saves, launch Unity, or claim UI acceptance. Expected result: 140 checks.

Full runtime compilation can use `CompileRuntime.ps1 -ManagedPath <existing-player_Data/Managed>`. This checks C# against Unity assembly references, not asset import or Play behaviour.
