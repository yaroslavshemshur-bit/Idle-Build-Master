# R22 — headless bot laboratory

Status: infrastructure base accepted by management on 2026-11-01 and merged into dev as c581be6 after the partial-report fix. Rebuild succeeded and 20/20 aggregation regressions passed on the integrated tree; broader economy coverage and campaigns remain future work. Gameplay authority remains the existing Domain/Application and [R11 §8](../GameDesign/R11_Crystals_And_Shop_Contract.md#8-обязательная-будущая-проверка-ботами). No balance, content or Unity source was changed.

## Run without Editor

Requires installed .NET SDK 9; no NuGet packages, Python dependencies, Unity assemblies, generated IDE files, import or Editor process. From the R22 repository root:

```powershell
dotnet run --project Tools/Bots/Bots.csproj -- --config Tools/Bots/balanced.json
```

The command creates a unique `Tools/Bots/results/<UTC>-<random-id>` directory. An explicit `--out <new-directory>` is supported; any existing destination is rejected. Each process owns a fresh laboratory profile and RNG; it never opens a player profile. Generated outputs/build directories are ignored by Git.

Infrastructure and sequential smoke verification:

```powershell
& ./Tools/Bots/Verify.ps1
```

For a built runner: `dotnet Tools/Bots/bin/Debug/net9.0/Bots.dll check`. Aggregate selected runs with `dotnet Tools/Bots/bin/Debug/net9.0/Bots.dll summarize <report1.json> <report2.json> ...`. The aggregator separates strategy/configuration (excluding seed), engine source hash, data hashes and versions. It reports horizon/world completions versus interruptions and conditional milestone median/range with reached/total counts. Unreached targets are censored, never assigned the timeout time. With one seed a range is one observation, not a distribution estimate.

Partial/error reports may omit/null `Milestones` and final digest: they count as interrupted with `observationsUnknown`, never as zero-time achievements. Known milestones from interrupted runs remain usable; missing targets are `unknownOrCensored` and excluded from medians/ranges. Watchdog `partialDataProvenance` is normalized to the ordinary metadata envelope. Only a complete source hash, all four asset hashes, compiled hashes and version stamp permit pooling. Incomplete metadata is explicitly labeled and each such report is isolated, including from other incomplete reports. All input reports are validated before any summary is printed: malformed JSON, duplicate fields, invalid stops/types/hashes/timestamps/configuration and incomplete completed results fail with exit 1. Summary exit 0 means valid aggregation, not successful simulation. Targeted process regressions use saved reports only: `python Tools/Bots/verify_summary.py` (Python standard library; no bot campaigns).

## Engine and real data

`Tools/Bots/Bots.csproj` compiles the existing Domain/Application source files plus three existing Authoring compilers. `AuthoringAttributes.cs` supplies only inert authoring attributes/ScriptableObject metadata; it emulates no engine/gameplay behavior. Presentation and Infrastructure are not linked. `Engine.Create` reproduces the production new-profile bootstrap (starting stage and earliest fixed Power offer), substitutes stable laboratory IDs, fixed epoch and specified root seed, and supplies the authored Reset/Shop catalogs.

`AssetReader` reads these source-controlled Unity text assets directly, then invokes their real `Compile`/catalog validation:

- `Assets/Project/Content/Authoring/GameContent.asset`;
- `Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset`;
- `Assets/Project/Resources/ResetBalanceTuning.asset`;
- `Assets/Project/Resources/ShopCatalog.asset`.

Paths are under `Unity Project [Idle build master]/IdleRPGBuildMaster/`. This is a restricted reader for the observed mapping/list/flow-scalar format, including Unity little-endian packed Int32 arrays; it is not a general YAML parser. Unknown, duplicate and missing fields fail closed. The sole audited omission, `EffectRecord.cooldownSeconds`, uses the existing C# initializer/default zero, recorded in `authoredDefaults`; no copied balance table is maintained. Future asset/schema formats require updating and testing the reader, not silent fallback. Raw SHA-256s, compiled content/balance hashes, engine/harness source hash, commit, dirty state, runtime and schema/rules/numeric/RNG versions are recorded. Current baseline is Schema6/Rules3/Numeric2/RNG1. Collection rules and other code-authored rules are covered by the source hash.

Simulation calls `CatalogGameplayLoop.Advance`, `GameSession.ExecutePersisted` and the normal `CombatBuildTransition`/clock adjustment. The persistence sink is in-memory only: transaction rollback is testable, disk durability is not claimed. No payment/ad provider, HTTPS clock, production service or player save port is instantiated. New-run UTC uses a fixed laboratory epoch plus virtual time; no timed daily rewards are issued.

## Policies and configuration

Policies see only `HeroScreenData`, pending equipment, Reset preparation and Collections projections. They receive no GameState, RNG, future encounter/loot or simulation session. The observer can snapshot state for metrics/digest but does not feed hidden state into policy decisions. All purchases, choices, claims, equipment decisions and resets use real commands; the harness never edits wallet/progress/combat results.

| Profile | Primary purchases | Power priorities | Reset minimum interval |
|---|---|---|---|
| balanced | Lowest displayed current stat; affordable single purchase, at most once/sec | P001, P002, P003 | 600 sec |
| specialist | Only configured `Specialty` (default Strength), once/sec | P001, P005, P008 | 600 sec |
| saver | Lowest displayed stat, once/60 sec, balance at least 5× quoted cost | P003, P002, P001 | 1800 sec |

These are experimental policies, not approved audience models or optimized builds. Profiles are JSON inputs; parameters are not inferred from the strategy name. Shared priority: resolve Power choice → newest gear → claim available Collections → eligible positive reset → primary purchase. Ties in stats follow enum order; other Power offers fall back to ordinal ID. Equip an empty slot or higher level, then higher rarity at equal level; otherwise sell. This simple policy does not optimize affixes/effects. Auto Push stays on, no manual farm target. Reset keeps offered portable Powers by configured priority then ordinal ID up to capacity. Ordinary carry follows the engine lottery; no guaranteed slots are bought or selected. An unexpected rejected/pending command stops the run with its reason, avoiding repeated invalid requests. The authored-world-complete boundary ends the run if no reset is currently chosen.

Config fields: `Strategy`, `Seed`, `Specialty`, `PowerPriority`, `PurchaseIntervalSeconds`, `ResetIntervalSeconds`, `ReserveMultiple`; `Activity` is `continuous` or `periodic` with `ActiveSeconds`/`CycleSeconds`. **Periodic means unattended online combat outside decision windows; it does not simulate application closure/offline rewards.** Unknown config keys and invalid values are rejected.

Limits: `VirtualSeconds`, `MaxActions`, `MaxEvents`, `MaxSteps`, `WallSeconds` (>0, ≤60), `LogLimit` (0…100000). Default limits are 600 virtual sec, 10000 commands, 100000 scheduler events/iterations, 30 machine sec, 1000 recorded rows; balanced demonstration uses 900 virtual sec to exercise a reset. Simulation advances in ≤1-second virtual slices, with the authored per-slice event cap and remaining global event budget. No game-duration sleeps. Machine stopwatch/cancellation are checked at iteration boundaries; a separate timer terminates the process at its wall deadline and writes an immutable last-iteration partial report if a call has not returned. This is a resource guard, not a real-time OS scheduling guarantee. Ctrl+C requests a partial cancellation report; forced external process kill/storage failure cannot guarantee a report.

## Reports and interpretation

Each run writes `config.json`, compact `report.md`, structured `report.json`, `events.csv` and `milestones.csv`. The watchdog fallback writes report JSON/Markdown and an empty events CSV; fields not observed before termination remain unavailable. Output reservation prevents concurrent writers. CLI status: 0 for world/virtual/action/event/step boundaries; 2 for runtime error, cancellation, wall deadline, rejected command, scheduler fault or inability to advance; 1 for invalid arguments/config/destination/provenance setup. All limit reasons remain explicit regardless of exit status.

JSON stores exact GameNumber values as `coefficient e exponent` strings and Int64 currencies as decimal strings. Metrics include EXP gains/spending/reset discard, Reset Points gained/balance, achievement crystals, first observed stages/bosses/unlocks, completed fight/run durations, commands, rejections, ordinary carry and item equipped lifetime. Still-equipped item lifetimes are right-censored. `Deaths` counts slices containing a downing (a lower bound if several downings occur within one slice). Stage/unlock/clear observation and strategy cadence use the ≤1-second slicing resolution, not subframe UI timing. `LongestNoProgressMicroseconds` means no new account-first recorded stage/unlock, including repeated runs. Open fights/runs are excluded from completed-duration lists. Duration/item lists are capped by `LogLimit`; `CompletedFights` and `Resets` retain total counts. `OmittedRows` counts truncated journal rows.

The journal contains significant decisions, milestones, deaths and carry/item-lifetime outcomes. Its streaming `DecisionDigest` includes omitted rows. `StateDigest` hashes the existing exact save DTO in memory; the full state is not a player save output. `deterministicDigest` hashes the result only, excluding machine duration, start UTC, output path and Git metadata. Replay with saved `config.json` and the same data/source hashes into a fresh output directory. Wall-limited results can differ with machine speed and are explicitly partial; determinism claims apply to identical completed logical horizons. No independent formula proof follows merely from replaying the shared engine.

Missing metrics are explicitly null in `Unsupported`: offline, daily rewards, shop/Reset-upgrade purchases and guaranteed carry. These mechanisms and long-duration achievement thresholds are not exercised by the first harness. Zero actual spending in a policy with no purchase commands is distinct from unsupported purchase coverage. The smoke set validates infrastructure, not game balance, audience behavior, UI/device behavior, save recovery or R10.6 performance.

## Evidence and next campaign

Standalone checks cover deterministic repeat/isolation, limits/cancellation/errors, rollback, purchase gates, restricted asset decoding and independent small-integer primary-price/large-number oracles. Process checks cover replay, reset, output collision, watchdog partial reports and aggregation. [Evidence](../../Tools/Bots/Evidence/README.md) records exact commands/results; [management handoff](../Правки/Reports/R22.md) remains the single task report.

After correction tasks and management integration: rebuild against accepted source/data, expand the observation-only policies and lab activity adapter for real offline settlement and trusted-time commands, then add daily claims, shop/Reset purchases, guaranteed carry selection and controlled monetization scenarios without production services. Specify campaign horizons/target definitions before running R11 §8 (15/30/60 active minutes, absences/missed days, reset frequencies, C002/3, 8-hour offline capacity, slots/achievements/carry/economy). First verify those adapters with targeted oracles/invariants; then run sequential bounded seed batches, aggregate censor-aware distributions and submit balance proposals for owner approval. Do not treat current profiles as that full campaign or silently alter balance.
