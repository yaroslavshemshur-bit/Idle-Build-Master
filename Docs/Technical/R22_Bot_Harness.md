# R22 — standalone laboratory, CE17 production adapter

Management acceptance 2026-11-02: CE17 merged as ac4f370; independent verification 97/97, 31/31, 6/6 and build 0/0. See [CE17 review](../ContentExpansion/Reports/CE17_Review.md). CE18A owns the next isolated filesystem/integration checks; laboratory results do not establish filesystem durability or balance.


Current scope: CE17 adapts the accepted R22 laboratory to CE12/CE13. It does not accept balance, audience models, monetization, filesystem durability, UI/device or performance. Historical R22 acceptance: c581be6; current task evidence: [CE17](../ContentExpansion/Reports/CE17.md).

## Build and bounded verification

.NET SDK 9, no NuGet packages/Unity assemblies/Editor/player profile. From repository root:

```powershell
dotnet build Tools/Bots/Bots.csproj --nologo --verbosity minimal
& Tools/Bots/Verify.ps1
```

`Verify.ps1` runs address-only checks and **one fixed CE17 smoke config twice**, not a campaign or seed grid. Its smoke has 246 virtual seconds, six active seconds and two actual 120-second absences. `check` also includes bounded deterministic 30-second legacy probes and a controlled 180-second post-Boss4 lifecycle fixture, repeated once. The latter starts with explicitly provisioned test prerequisites/stats/currency/reset upgrades: it proves command wiring and repeat traversal, not natural progression speed. No fixture provisioning is reachable from CLI config or policy.

For explicit replay into a fresh output directory:

```powershell
dotnet Tools/Bots/bin/Debug/net9.0/Bots.dll --config Tools/Bots/ce17-smoke.json --out Tools/Bots/results/new-name
```

Optional `--expect-source`, `--expect-content`, `--expect-balance` pin reported SHA256/compiled hashes. A wrong source hash is rejected before creating output. Build embeds hashes of compiled input files and the project file; every invocation refuses stale executable/source pairs and requires rebuilding. The runner records Git commit/dirty state, source hash, raw hashes of four actual assets, compiled hashes, schema/rules/numeric/RNG/content, CollectionRules, reset tuning hash, shop signature plus its SHA256. No runtime JSON/staging catalog replaces authoring assets. Reader consumes the same bytes it hashes; unknown/duplicate/missing fields and undefined enum ordinals fail closed. CE12 assets have no tolerated field omissions.

## Shared engine and services

The project links existing Domain/Application sources and three real Authoring compilers. Attribute stubs contain no gameplay. `Engine.Create/Restore` use the production Schema7/Rules4/Numeric2/RNG1/content-expansion-v1 stamp, compiled Reset/Shop, CE06+CE07 achievement policy and `progressExpAwards:true`. The loop/clock/reward/offer/build transition policies match GameRoot. Catalog parity is checked against Unity production evidence: 4 locations /44 stages /404 encounters, P001–P025, four named items plus six procedural definitions, identical MechanicalHash/BalanceHash.

Commands use `ExecutePersisted` with an in-memory sink. Strict DTO roundtrip uses the existing `GameSnapshotDto.ToState`; the standalone program does not instantiate Unity JSON codec or filesystem persistence. Progress marker, cumulative incoming damage, unlocks, temporary effects/expiry, scheduler/RNG, offers, claims and carry rights participate in the full DTO state digest. Loading snapshots does not issue rewards.

`LabServices` is isolated and opt-in. `TimeService`/`AdService` are `unavailable` by default or `verified_stub`. The latter labels a simulated verified service response, never an actual HTTPS request/ad/payment integration. The time adapter uses `RewardTime` proofs, active/inactive interval transitions, fresh proof per daily claim, periodic revalidation and actual `RewardTimeCommand` transactions. Unavailable time grants no daily/active credit; offline time is never active time. Activity windows are half-open; daily actions occur while foreground decisions are active. No retrospective interval is awarded before the first proof. A virtual-horizon checkpoint flushes the final observed interval if action budget permits.

`Activity=offline` uses actual `MarkOfflineDeparture`/`SettleOfflineReturn`; combat is frozen and only the completed eligible farm target can reward virtual clears. `periodic` retains the old meaning: unattended **online combat**, with policy decisions limited to active windows. Offline rewards, fresh-time daily claims and verified-ad results use engine commands/settlement only; no copied formulas or direct reward writes. `UseOfflineAd` and `UseCarryAd` require `AdService=verified_stub`; receipts/gates still decide eligibility. Actual production providers/IAP are unavailable and out of scope.

## Policy and campaign goal

Policies receive public Hero/equipment/Collections/reset/shop/world projections, never GameState/RNG/future loot. Declaration order controls `PowerPriority`, `ShopPriority`, `ResetUpgradePriority`; `Strategy` and exact `Specialty` choose primary purchases as in R22. Empty-slot / higher-level / higher-rarity equipment decisions are unchanged. Power preferences can name any approved P001–P025; they do not grant eligibility or ownership. Shop/reset quotes, limits, gates and prices come from the engine; no balance table exists in the bot.

`CarrySlots=0..2` is a desired **purchase target**, not an endowed right. Capacity must be bought with available crystals after manual C002/3 claim. `UseCarryAd` requests the authorized lab placement only after reset access; selection uses real `CarrySelectionCommand` for highest-level equipped instances up to the public capacity. Reset consumes only the actual selected rights and normal lottery.

`FarmStage` is optional, validated against ordinary production stages; the policy acts only when the public stage is completed/accessible. `FarmStageCommand` turns AutoPush off and starts a battle through the engine. No teleport, direct stage switch or AutoPush state write exists in runner policy.

`CampaignGoal`:

- `first_world_complete` (default): stop `authored_world_complete` after Boss4. No subsequent purchase/reset can consume that boundary.
- `account_lifecycle`: record Boss4 and continue decisions. `PostWorldAction=farm_reset` (default) exits the retained completed Boss snapshot via a real farm command, then reset/purchase rules continue. `ResetOnlyAfterWorld` optionally prevents early resets; `ResetIntervalSeconds` remains explicit. The next run uses normal current-run world gates.
- With `PostWorldAction=wait`, no terminal action is selected. Retained terminal snapshots advance **laboratory elapsed time**, not frozen combat time, in bounded one-second idle steps until the next active decision/service/limit. No free clears, fake rewards, busy loop or `cannot_advance` is generated by this expected boundary. Inactive decision windows likewise wait for activity.

Unknown config fields, duplicate JSON fields, invalid values/IDs/service modes are rejected. Source check fixtures cannot be selected by a config. Action/event/step/virtual/wall guards, immutable output reservation, watchdog partial reports and cancellation remain active; no game-duration sleeps.

## Metrics and aggregation

Reports retain exact number strings and deterministic DTO/decision/result digests. Added observations cover all Power eligibility/ownership, four Bosses, D10–280, C001–C008 and C002/3 access. Final projections show all known Collection counters/claims and all reset levels/gates, including zero. Metrics count real shop/reset purchases, farm commands, carry selections, new named instances, per-Boss current-run clears, new Progress tiers, currency earned/spent and idle time. Service counters are null when that mechanism was not exercised/available, and numeric zero when exercised with zero outcome. A failed loader/watchdog checkpoint has unknown unobserved metrics, not inferred zeroes.

`CompletedFights` counts observed combat completion boundaries and is a lower bound when one Overkill slice chains several clears. `Deaths` remains a lower bound for slices containing downing; duration arrays exclude open/censored fights/runs. Idle terminal snapshots produce no completed fights. Journal/duration caps and omitted-row digest behavior remain explicit.

New reports have `labFormat=2`, complete config and declared target IDs from the compiled catalog. Summaries group by config excluding seed, source/data/compiled/version/rule signatures and target declarations. Legacy R22 format1 reports remain readable, in separate groups. Reports with incomplete provenance are isolated; partial reports with confirmed matching provenance retain their known observations. Missing/unreached targets are censored, including targets not reached by **any** run; no timeout is substituted into median/range. Metric aggregation reports known/known-zero/unknown separately. `python -B Tools/Bots/verify_summary.py` exercises report fixtures only, no simulation.

Future R11 $5/$20/audience/time-to-target and 1–2-month experiments require a separately issued campaign protocol. Current controlled wallet/right fixtures are not payment grants, distribution estimates or money/economy acceptance. Disk fault/recovery/retry remains CE18A. Runtime/catalog/balance/art are unchanged by CE17.
