# R13 — shop and offline ad rewards

2026-10-31. Accepted by management and merged into dev as c54c28e; owner visual/gameplay acceptance remains pending.
Authoritative gameplay: [R11 §4–6/9](../GameDesign/R11_Crystals_And_Shop_Contract.md). Base: `dev/72d5c17`; branch `feature/r13-shop-offline-rewards`. Management reran 40/40 shop/ad checks (dd0e434); merge tree equals the verified feature tree. No push.

## Catalog and purchases

- `Resources/ShopCatalog.asset` → `ShopCatalogAsset.Compile()` → immutable Domain `ShopCatalog`, revision `r13.1`. Prices stay checked Int64 throughout. Stat effects use GameNumber.
- STR/VIT/AGI/DEX: five levels, 50/100/200/400/800 each, ×1.5 per level (cap ×7.59375). The shared modifier graph applies them independently of purchased EXP points; the shared combat transition preserves HP fraction and updates clocks.
- Offline: 3/4/6/8/10/12 hours; transitions 10/20/30/100/200. Carry: 0…2, 200 then 2000, claimed C002/3 required. No R14 selection or retention-curve changes.
- `QuoteShop(product)` captures profile, product, current level, catalog signature, price, unlock and before/after effect. `PurchaseShopCommand` rechecks relevant context without invalidating on ordinary combat revisions. Changed price/unlock requires a new confirmation; an already purchased level returns `ShopAlreadyApplied` without buying another level.
- The level is the compact permanent receipt. `ExecutePersisted`/SaveCoordinator commit debit and level together; existing recovery resolves commit-then-exception. No additional wallet or save file. UI reads only GameRoot's confirmed snapshot.

## Offline and advertisement lifecycle

- Departure saves `OfflineAccountingState.FrozenCapSeconds`. Shop purchases are rejected while suspended; the next departure uses the new level. Session settlement always passes this frozen cap to the calculator; the old balance constant remains only for legacy calculator callers/content-hash compatibility, not as an additional gameplay cap.
- Positive settlement credits ordinary rewards immediately and records its original EXP, settlement ID, run, sequence and applied cap. Zero settlement preserves the offer; repeated settlement cannot revive it. Closing UI/reload preserves it; successful reset expires it.
- `AdvertisementRewards` stores the latest offer separately from one attempt and compact monotonic settlement/attempt/paid boundaries. A newer settlement can replace the offer while the old attempt retains its own reward. No queue of offers or unbounded callback log.
- Start saves attempt ID/profile/placement/run/target before calling `IAdvertisementProvider`. Unknown outcome remains pending; only `VerifiedSuccess` grants the captured EXP once. Cancelled/failed outcomes permit retry of the offer. Pending blocks reset, not combat or base offline settlement.
- `AdvertisementRuntime` serializes result commands, reconciliation and explicit abandonment. Thirty monotonic checking seconds unlock a persisted `CanAbandon`; video duration does not count. Losing continuity may restart the pre-threshold timer. Reconcile uses the same attempt, never another video; a delayed result is observed after the request timeout.
- Known success that failed to save stays queued ahead of abandonment. A saved abandonment rejects late success. A storage failure leaves the confirmation and pending attempt intact. Old callbacks remain harmless after reload and operation-ring eviction.
- Production uses `UnavailableAdvertisementProvider`: no viewing, pending creation or fake reward. Future adapters must complete `Show` when the video closes (Unknown if verification is unresolved), report only verified success, and reconcile the original attempt. Initialize via `GameRoot.InitializeAdvertisements(provider)` on the serialized Unity context. Video lifecycle calls `RewardsRuntime.SetAdvertisementActive`; R12 retry/excluded-time tests remain covered.

## Versions and migration

- **Schema5 / Rules2 / Numeric2 / RNG1**. New DTO data stores shop levels, frozen cap, offers, attempts and compact receipts; GameNumber uses its existing string coefficient/exponent representation.
- `ShopSaveCompatibility` validates Schema4 then adds defaults. Schema3 first passes the existing R12 retrospective-reward migration, then the same R13 step. SaveCoordinator publishes and verifies a new generation before activation; old generations remain available.
- Profile, progression, R12 wallet/counters/claims/time and existing rights are retained. Existing suspended Schema3/4 absence gets its original six-hour cap; subsequent departures use the shop. Non-suspended migrated profiles begin at the three-hour shop baseline. Numeric1/unknown incompatible versions are still rejected without replacing files.
- Price/catalog changes invalidate outstanding quotes. Future changes to multiplier semantics or saved combat interpretation still need an explicit migration/rebase; this delivery does not authorize arbitrary tuning changes to existing saves.

## UI and R14 handoff

- Editable `UiRoot.prefab` contains `ShopPanel`; `ShopScreenBuilder.Apply` is the editor authoring entry. Runtime Ensure supports existing isolated fixtures. Both bottom Shop and Hero crystals route to `GameplayPanel.Shop`; Collections retains enum index 4 for persisted view compatibility and moves to the compact top button with reward indication. R12 Rewards remains separate.
- Six catalog rows, exact wallet/shortage, locked/max states, confirmation, unavailable packs, offline offer and checking/abandonment dialogs support RU/EN. Purchase dialogs do not pause combat. Layout follows existing lower-window skin; final HUD composition remains R17.
- R14 reads `GameSession.ReadShop().Carry`, reuses `QuoteShop("carry")` / `PurchaseShopCommand` and the confirmed UI port. Do not add another price table or capacity wallet. Extend the existing ad attempt/runtime/DTO with the carry placement and target/grant rules; only `offline.exp` is accepted in R13. Keep existing offline receipts and migration support.
- **R14 ad carry slot is available at the first available reset without C002/3.** C002/3 gates permanent carry slots and ordinary retention upgrades only. R13 does not implement that ad placement, selection or the forty-level curve.

## Verification and limits

- Runner: [Run-R13Checks.ps1](../../Tools/Codex/Run-R13Checks.ps1), targeted Unity EditMode classes; no real HTTPS or monetization service.
- [Raw run history](../UI/Verification/R13-Baseline.json) retains earlier failures; [latest unique outcomes](../UI/Verification/R13-Baseline-Latest.json) supersede them by filter. Each run records UTC, commit, working tree and source SHA256. Repeated passes are not added together.
- Coverage includes actual root/prefab navigation and confirmed purchase UI, all prices/caps, Int64 boundaries, stale/replayed purchase, VIT HP fraction, every offline cap and efficiency, base/extra EXP, pending/reload/checking/abandon/late callback, reset guards, pre/post-publication failures, Schema3/4 and R12 rewards regressions.
- Historical UI tests were updated for top Collections; the synthetic stat fixture now includes its R12 collection receipt. Production validation was not weakened. Earlier hidden-panel wiring and test failures are retained in evidence.
- No Play, native UI automation, full suite, build, IL2CPP/device, bot or performance acceptance. Owner checks RU/EN at 1206×2622 and 1080×1920 with Safe Area, live combat/VIT, navigation, confirmation and reopening offline rewards. Real ad/IAP delivery remains the separate monetization stage.

Current verification totals, commits and review status: [R13 report](../Правки/Reports/R13.md).

## Android AdMob test integration — 2026-11-11

- The official [Google Mobile Ads Unity v11.6.0](https://github.com/googleads/googleads-mobile-unity/releases/tag/v11.6.0) is vendored. Android uses the standard Mobile Ads SDK 25.5.0 and UMP 4.0.0. The project uses the shared Gradle template and existing Firebase EDM for both SDKs.
- The Android player uses the game's AdMob App ID for UMP and Google's demo Rewarded unit for `daily.crystals` (10 extra crystals) and `offline.exp` (double EXP with one copy of the item reward). The saved attempt resolves on close after Google reports a reward. Early close, failure and a lost callback grant no ad reward. The test unit also serves combat revive, reset-point refund and combat boost. Each of the five placements maps to its own publisher unit for later activation. Revive holds the active recovery timer while the ad is showing.
- UMP refreshes consent on launch. Ad requests require `CanRequestAds()`. Settings exposes ad privacy choices when UMP requires them. To verify the game's own consent form, publish a European regulations message with a public privacy-policy URL and use the game's own AdMob app ID.
- The demo ad unit can stay in use while verifying the game's own consent form. Existing `ad_flow` events use `provider=admob` and `simulated=1` for this integration. Full monetization requires the store link, `app-ads.txt` verification and readiness approval.
- Unity EditMode passed all 60 focused ad, shop UI, carry UI and ad privacy tests. The wider shop/settings run passed 118 of 123, with failures in shop expectations and reset persistence. The daily/reward persistence run passed 97 of 98, including daily ad settlement and commit retry; the failure was a missing Collection fixture counter. NUnit reports are in the ignored Unity Builds directory. Android packaging and device delivery are pending. Changes are in the dev working tree.
- The five-placement wiring passed 48 of 48 focused Unity EditMode tests, including mapping, daily crystals, offline EXP, revive, reset-point refund, combat boost and the privacy entry. The NUnit result is in the ignored Unity Builds directory (AdMobFivePlacements.xml).
