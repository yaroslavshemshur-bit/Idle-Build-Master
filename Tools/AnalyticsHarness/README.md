# Local analytics verification

Run from the repository root with the existing .NET 9 SDK and Python:

```powershell
python Tools/AnalyticsHarness/generate_schema.py --check
dotnet run --project Tools/AnalyticsHarness/AnalyticsHarness.csproj
powershell -NoLogo -NoProfile -ExecutionPolicy Bypass -File Tools/AnalyticsHarness/CompileUnity.ps1
python Tools/AnalyticsHarness/collect_evidence.py
python Tools/AnalyticsHarness/analyze_export.py <export-directory>
```

There are no NuGet/paid/network dependencies. Authored assets use the existing restricted Bots asset reader; gameplay uses production Domain/Application sources. Native atomic File.Replace checks require ordinary filesystem permissions (the Codex sandbox may reject this Windows API). All test files live under ignored `artifacts/`; no player save directory is used. Generated `bin/`, `obj/`, archive capacity fixtures and compiler projects are excluded from Git.

`LocalOracle` records detailed committed batches and independently compares decisions/outcomes with aggregate output. `.NET`/FakeClock measurements do not certify Unity frames, Android CPU/GC, full queue RAM or AOT. Actual Editor/Play/device tests are separate and were not started.

`generate_schema.py` only regenerates the event definition mirror. `ensure_meta.py` only creates missing metadata for the owned analytics assets. The authoritative implementation state, source map and owner decisions are in `Docs/BalanceWeek/AnalyticsImplementation.md`.
