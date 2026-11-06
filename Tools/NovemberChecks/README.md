# November corrections checks

Run from the repository root with .NET 9:

```powershell
dotnet run --project Tools/NovemberChecks/NovemberChecks.csproj --verbosity quiet
```

Compiles the actual Domain/Application sources and reads the authored catalog through the existing AssetReader/Engine. Uses isolated in-memory fixtures and JSON DTO roundtrips; never opens a user profile. Managed exceptions are printed with a failing exit code.

Current result: 655 scoped assertions, including localization/data coverage, conditional item RNG, purchases, daily advertisement receipts, offline thresholds, RP formulas/HP, N07/N21/N40 and reset/reload behavior. This count is assertions, not 655 Unity tests. No bot campaign, balance calibration, Play Mode, device or real advertisement SDK is exercised. Unity UI regression evidence and the limits of verification are recorded in Docs/IterationNov/November06Status.md.
