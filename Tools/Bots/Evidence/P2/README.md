# R22 P2 — partial report aggregation regression

2026-11-01, `feature/r22-bot-harness`, correction based on management commit `a857a16`. Scope: summary reader/aggregation only; no simulation, Unity or primary R18 worktree activity.

Before correction, the supplied `Management/early-watchdog-report.json` reproduced exit 1 after printing interrupted=1 and then failing on missing Milestones. After correction:

```powershell
dotnet build Tools/Bots/Bots.csproj --no-restore --nologo --verbosity minimal
python Tools/Bots/verify_summary.py
dotnet Tools/Bots/bin/Debug/net9.0/Bots.dll summarize Tools/Bots/Evidence/Management/early-watchdog-report.json
```

Build: **0 warnings, 0 errors**. Scoped process checks: **20/20 passed**, each process bounded to 15 machine seconds. No bot campaigns; fixtures derive explicitly from the saved real sample and management watchdog report. Python uses only the standard library. Earlier 36 internal/5 process checks were already rerun by management and were not rerun for this summary-only change.

The exact reproduction now returns **exit 0**:

```text
All reports: total=1, completedHorizonOrWorld=0, interrupted=1
balanced/incomplete-report-1: total=1, completedHorizonOrWorld=0, interrupted=1, provenance=incomplete; isolated report, observationsUnknown=1
```

[checks.json](checks.json) preserves code/script SHA-256, case names, process exit codes and captured stdout/stderr. Cases cover early watchdog; error without observations/digest; mixed confirmed success/error; separation of incomplete provenance; normalized complete watchdog provenance; unknown/null observations; partial asset/version manifests; and rejection of malformed JSON, duplicate fields, unknown status, bad types/hashes/config/timestamps and incomplete successful reports. Invalid batches publish no summary. Exit 0 means aggregation succeeded, not that interrupted runs completed.

For the mixed confirmed success/error fixture the reset milestone remains reached=1/2, unknownOrCensored=1, median/range=394/[394,394] seconds; no synthetic zero or timeout achievement. Two reports with incomplete versions remain two isolated groups. Known watchdog observations with matching full provenance can join the experiment and contribute their observed timestamps.
