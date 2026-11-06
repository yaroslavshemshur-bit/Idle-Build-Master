# Real progression / target-power comparison

Runs the shared production Domain/Application engine against current authored assets. No player profile is written. The Telegram save is used only to verify the target power IDs; its currency, purchased stats, equipment, collections and reset upgrades are never imported.

## Protocol

- Three preparation seeds (1, 2, 3), new account, 12 real resets. Reset immediately after boss 4, or after 600 active seconds without new campaign depth/stage completion when reset is available. Earlier cycles may therefore end before boss 4.
- All offered gear is resolved. Equip only when a weighted score of actual derived damage rate, HP, accuracy, evasion and block improves; sell otherwise. Item effects that are purely reactive are not valued by this heuristic.
- Every five simulated seconds allocate the EXP balance equally to four base-stat purchase budgets. Purchases use actual game prices and affordable-count quotes.
- Claim earned collections. Spend actual RP on the cheapest available next upgrade; prioritize the first power carry slot when affordable. No paid products, ads, daily claims, offline income or crystal shop spending.
- Target choice/carry priority: P015, N68, N66, P013, P009, N44, N31, N07, P001, P002, P003. If no target is offered, choose the first offered ID alphabetically. This is a reproducible heuristic, not an optimal build search.
- Fork each preparation checkpoint into `natural` and `forced`. Natural uses real unlocks/offers. Forced replaces only the run's powers with exactly the eleven target powers and suppresses further power-choice milestones; it also unlocks those powers to keep the diagnostic state valid. Currency, stat purchases, gear and permanent upgrades are unchanged.
- Each final run receives 24 active simulated hours. After 15 minutes without forward progress AND without a further 1 percentage point net reduction of enemy HP, farm the last completed ordinary campaign stage for 30 minutes, then retry Auto Push. Stop at e100 if reached. The campaign and endless share this time budget.
- Preparation advances in at most one-second slices; paired runs in at most five-second slices, retaining the production event scheduler. Decisions take no simulated time. CPU guard 570 seconds per process. A CPU-limited result is incomplete, not a gameplay wall. Time-limited results are lower bounds, not proof of impossibility.

The earlier full-save experiments are excluded: they imported hundreds of trillions of EXP and did not represent the requested player trajectory. `results/` is ignored and may contain those obsolete `campaign-*`/`endless-*` files; only `real-*` belongs to this protocol.

## Reproduce (repository root)

```powershell
dotnet build Tools/EndlessBalance/EndlessBalance.csproj -c Release
dotnet Tools/EndlessBalance/bin/Release/net9.0/EndlessBalance.dll prep 1 Tools/EndlessBalance/results/real-prep-1.json
dotnet Tools/EndlessBalance/bin/Release/net9.0/EndlessBalance.dll natural 1 Tools/EndlessBalance/results/real-natural-1.json Tools/EndlessBalance/results/real-prep-1.json.snapshot.json
dotnet Tools/EndlessBalance/bin/Release/net9.0/EndlessBalance.dll forced 1 Tools/EndlessBalance/results/real-forced-1.json Tools/EndlessBalance/results/real-prep-1.json.snapshot.json
```

Repeat seeds 2 and 3. Optional fifth argument is the supplied binary JSON-envelope save path, for checksum/target-list verification only. Reports include exact simulated time, stop reason, earned/sale/spent EXP, actual RP, checkpoint summaries, each boss completion, endless wave time, enemy-family combat time/deaths and failed-push checkpoints. Snapshots support inspection but are not compatible-profile migrations.

Use a completed preparation checkpoint for each pair. Resume a bounded process with the same mode/output, its current `.snapshot.json` as argument four, the original save path as argument five, and `--resume` as argument six. The JSON report beside the snapshot stores the bot controller; paired runs refuse legacy checkpoints without it. No progress is inferred from an incomplete CPU-limited result. Run `./Tools/EndlessBalance/VerifyReports.ps1` after all six final runs complete.

## Accelerated funding audit — 2026-11-06

Owner requested prepared profiles with directly granted RP/upgrades, without earning preparation again. Results and limitations: `Docs/BalanceWeek/AcceleratedBalance20261106.md` and `.json`. All runs have ended or were stopped at the owner's request; incomplete checkpoints are not gameplay walls.

Modes `boost-natural` / `boost-forced` grant 13,319,199 RP and position the profile at location 5. Modes `endless-natural` / `endless-forced` grant 1,200,000,000 RP and position it at e1. Existing stats/gear remain; these are diagnostic fixtures. A second carry slot costs 1B from that budget. Other upgrades use actual purchase commands/prices.

Optional flags after the normal positional arguments: `--grant=N` overrides the grant; `--stay` preserves the current frontier; `--reset-start` performs one actual reset after purchases; `--target=N` changes the endless goal (default 100); `--through-5` stops after boss 5. Resume uses the existing `--resume` argument position and never reapplies a grant. Boost/endless horizon is 30 simulated days, CPU guard 570 seconds per process. A 12-hour repeated campaign blocker or endless fight threshold is a diagnostic stop, not proof of impossibility. The earlier one-hour endless threshold was continued for the published results.

The headless loop uses the same gameplay policies and scheduler with a 100,000-event batching budget. A current-version control replay matched events, steps, earned/sold/spent EXP and final state; elapsed time differed by 0.000103 seconds. `downedSteps` counts simulation steps with a down, not exact deaths. Checkpoints are saved every 30 machine seconds; user-stopped reports contain the last saved state. `ReportAccelerated.py` exports those saved results without running bots. Raw fixtures/results remain ignored. Historical `real-*` results above predate the new item-stats upgrade.
