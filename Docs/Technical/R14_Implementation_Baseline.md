# R14 — equipment carryover

2026-10-31. Accepted by management and merged into dev as f8e342a, branch `feature/r14-equipment-carryover`, base `dev/fcc163a`. Management reran 94/94 scoped checks (7c8f841); merge tree equals the verified feature. Final source and four asset hashes match compilation evidence. No push. Visual/gameplay acceptance remains with the owner.
Authority: [R11 §4–6/9](../GameDesign/R11_Crystals_And_Shop_Contract.md).

Compatibility boundary decided before implementation: Schema6 / Rules3 / Numeric2 / RNG1.
Schema3–5 / Rules2 profiles with any positive legacy equipment upgrade are explicitly incompatible; no conversion, refund, deletion or replacement profile. Profiles without those purchases retain supported R12/R13 migration, wallet, rights and progress. Unknown old reset tuning is not silently rebased. New-rule profiles preserve selections and temporary rights through the common save generations.

## Ownership and commands

- `RunState.CarrySelection`: distinct equipped instance IDs; `TemporaryCarry`: one ad-earned right for this run. `AccountState.Shop.Carry` remains the permanent R13 capacity. `CarryoverRules.Capacity` sums them (0…3); selection is optional and free.
- `CarrySelectionCommand(runId,itemId,selected)` sets/removes an explicit state. Repeated selection cannot consume another place. Full capacity rejects the new item without replacing existing choices. Wrong run and unequipped IDs reject; ordinary combat revisions do not invalidate unrelated selection.
- After an applied command, removed/replaced equipped IDs are pruned in the same draft before persistence. Selling another candidate preserves selection. DTO validation rejects malformed, duplicate or over-capacity selections rather than selecting replacement items.
- `PurchaseShopCommand` and `QuoteShop("carry")` remain the only crystal purchase path, including from preparation and while an ad is pending. No additional wallet/catalog/refund policy.

## Ads and atomic reset

- `StartAdvertisementCommand` / `AdvertisementRuntime.Start` accept `offline.exp` or `reset.carry`. Target is settlement ID for offline and run ID for carry; profile, run, attempt sequence and target are validated before grants. One shared pending attempt serializes both placements.
- Carry verified success sets `TemporaryCarry` once. Subsequent carry attempts in the same run reject even if the last ad receipt now belongs to offline. Offline EXP receipts/high-water marks remain independent. Schema5 attempts without explicit target derive it from their existing offline reward during load.
- R13 checking/reconcile/monotonic 30 seconds/persisted abandon/known-success-first paths are reused. Pending of either placement blocks `ConfirmReset`, never combat. `CanPrepare` allows reopening preparation while reset is blocked, so the player can check/abandon or buy capacity.
- Production provider remains unavailable. SDK/payment connection is a separate monetization stage. No local fake success. The R12 active-time exclusion lifecycle remains connected to the shared runtime.
- `ResetPreparationData.ContextId` includes capacity, temporary right and sorted selected IDs. A stale reset summary cannot consume an unseen selection change.
- Selected instances survive without consuming lottery rolls. Other equipped instances use independent deterministic old-run lottery draws; the dedicated stream and committed receipt preserve R10 retry semantics. Inventory/slot/ID/affixes/effects survive unchanged; no new collection discovery.
- The new run starts with empty selection and no temporary right, even if the old selection was empty. Permanent capacity survives. Rewards, retained items, consumed temporary right, offline-offer expiry, old-run completion and new RNG/run are one persisted snapshot. Failed/ambiguous publication uses existing SaveCoordinator recovery.

## Prices and compatibility

- `ResetRules`/`ResetTuning` and `Resources/ResetBalanceTuning.asset`: equipment cap 40; step 0.02; base 1000; ratio 1.5; claimed C002/3 gate unchanged. Both real price evaluation and deferred bulk quotes use the existing GameNumber price series and round each level independently.
- First / fortieth / total: 1000 / 7,371,554,881 / 22,114,662,659 Reset Points. Level 40 is 80%; no ordinary guarantee and no further debit. RU/EN information and authoritative Prestige/reset formula documents match.
- `CarrySaveCompatibility` validates legacy equipment and tuning, chains R12/R13 migration, validates the original snapshot, then assigns Schema6/Rules3 and the known new reset tuning hash. Only the equipment-related tuning fields change; with zero old equipment levels there is no active combat effect to rebase. All other tuning must match the known legacy baseline. Numeric/RNG semantics remain unchanged.
- Migration publishes a verified new generation before activation, retaining old bytes. Unsupported positive old levels fail without overwriting/falling back/replacing the profile. Current Schema6 directly restores selection, temporary capacity, R12/R13 rights and ad state through the same three generations.

## UI and verification

- `ResetCarryControls` extends the existing preparation presenter; `ICarryScreenPort` routes through GameRoot. Checked rows show 100%, others show ordinary chance; counter shows used/available. Explicit full/stale/item-gone/save messages preserve existing selection.
- Permanent purchases and explicit ad abandonment reuse the existing ShopPanel confirmations. Purple R06 reset remains direct, with no final confirmation or pause. Power selection, equipment navigation and result handling remain intact.
- `CarryoverScreenBuilder.Apply` authors controls/buttons into the existing editable UiRoot prefab. Runtime binding reuses those serialized elements. Existing skin/fonts are used; R21 shop design and HUD work are not part of R14.
- [Runner](../../Tools/Codex/Run-R14Checks.ps1), [history](../UI/Verification/R14-Baseline.json), [latest unique cases](../UI/Verification/R14-Baseline-Latest.json), [compilation](../UI/Verification/R14-Compilation.json). Runs retain UTC, filters, commit, working tree and source SHA256. Prior failures and the corrected empty partial-class filter remain in history; reruns are not summed as unique cases.
- Scoped checks cover exact price oracle, all caps/gates, 0–3 selection, stale inputs/replacement/reload, shared ads/late callbacks/save races, lottery identity, pre/post-publish reset/migration faults, actual root/prefab purchase confirmation and language switching, plus R12/R13 and reset regressions.
- No Play/native UI/full suite/performance/bots/build/device acceptance. Owner checks both target aspect ratios/Safe Area, click targets/checkmarks, long RU/EN text/scroll, live combat, item replacement, direct reset/results and reload. Real ads cannot be manually rewarded until the later provider integration.

Final counts and commits: [R14 report](../Правки/Reports/R14.md).
