# CE18A — integrated technical and real-file verification

2026-11-02. Base assigned: `50a2219477e15beee61ecd67cd11c0deceb73e7f`. Shared autonomous worktree; no separate feature commit made by executor. HEAD at final source capture: `8c2e849fc52ad217fe6579292cd168d32b0f3f9f`. Exact source hashes: `../Evidence/CE18A/SourceHashes.json`; this is a working-tree validation, not a claim that HEAD alone contains the tests. Management owns commit/merge.

**619/619 scoped EditMode PASS**, failed/skipped/inconclusive 0. Includes **65 new real-file cases** (55 CE18APersistenceTests + 10 CE18AEffectFileTests) and **554 existing targeted regression cases**, newly executed. No production code, game asset, balance, version or validation changed by CE18A. Compilation completed, errors0/warnings0. No production blocker found in executed cases.

## Implementation and reproduction

`CE18APersistenceTests` reapplies R104 fault scenarios to actual CE12/CE13 ProductionCatalogBinding, shipped catalog and strict Schema7 codec. It covers all 11 SaveWriteStage values, first-write and existing-generation cases (BeforeDelete only where deletion can occur), real exclusive file handles, stale writers, readback damage, ambiguous published outcome, profile guards and cleanup failure. Intended fault snapshots change EXP, Progress tier, incoming damage aggregate and all RNG streams together; exact bytes prove all-old or all-new publication. Additional production shop/ad tests verify debit, pending after reload, and rewarded receipt retry across before/after publication. VerifiedSuccess is a controlled test input, not real SDK evidence.

`CE18AEffectFileTests` uses real FileSaveStore in isolated temporary directories for timed P013/P016/P020/P021 effects and continuation, fixed offers, all I002–I004 queue/equip/carry/reset identities, and completed-encounter I004/C008 HP-ratio transitions. Existing CE04–CE13 tests supply independent mechanics/oracle regressions, production full D10–280 route and damage/action semantics.

```powershell
unity recompile --project-path 'W:/Projects Ya/Idle Build Master/Idle-Build-Master/Unity Project [Idle build master]/IdleRPGBuildMaster' --json
& Tools/Codex/Run-CE18AChecks.ps1
```

Runner defaults enumerate exactly the accepted 25 groups. Initial new persistence53 passed; after strengthening, final55 passed. Final effect file10 passed. Repeats are not added to619. `Summary.json` and individual class JSON are authoritative counts.

Current installed command schema requires `run_tests --mode editor` (result Mode EditMode); old `--mode EditMode` returned HTTP400 before running tests. An immediate post-recompile request also returned HTTP400; after reload, the same explicit editor request succeeded. No failed assertion was hidden. Final CE18APersistence55 was collected via `test_status` after the direct request; remaining groups via runner. Latest audio changes are separate CE23; additional audio12/12 is excluded from619 and superseded by its owner’s final recompile/check.

Legacy tests regenerate fixture JSON under historical CE05–CE08/CE12 evidence paths. Generated outputs were copied into CE18A and historical bytes restored, rather than rewriting old acceptance evidence.

## S01–S16 traceability

| Contract | Executed evidence | Result / boundary |
|---|---|---|
| S01 | CE18APersistence exact-generation matrix; CE18AEffectFile timed continuation | PASS production files, ordered state/identity/RNG bytes and resumed timeline |
| S02 | CE18AEffectFile 4 timed power cases; CE04Effect overlap/expiry/stale revision | PASS file continuation + independent effect oracle |
| S03 | CE04Effect P014/P023/P025 and in-flight capture; CE13Achievement fatal/action boundaries | PASS mechanics/safe point; no separate disk fault at each individual effect boundary |
| S04 | CE18AEffectFile AlreadyFormedStarterOfferSurvivesNewDepthUnlockAndReloadWithoutOwnership | PASS file offer/RNG and later gameplay unlock |
| S05 | CE18AEffectFile NamedItemQueueEquipSelectionAndCarryRoundtripOnProductionFiles and completed equip/claim | PASS I002–I004 production file queue/equip/selection/reset identity, no duplicate reset |
| S06 | CE18APersistence ProductionShopAndPendingAdRemainExactlyOnceAcrossDiskFault and PublishedExceptionCommitsPurchaseOrResetExactlyOnceAcrossRestart; CE13Collection | PASS files for shop/ad/claims/reset publication/retry; real provider NOT_RUN |
| S07 | CE04Effect frozen snapshot; CE13Progress frozen offline factor/no damage replay | PASS frozen mechanics/codec; separate filesystem fault during an actual offline settlement NOT_RUN |
| S08 | CE12Persistence strict incompatibility nine cases; CE13Progress missing marker | PASS production files/bytes and no Transform/fallback |
| S09 | CE12Persistence generations/corrupt newest; CE18APersistence recovery | PASS real files unchanged on restore |
| S10 | CE12Persistence incompatible newest/middle | PASS no incompatible bypass |
| S11 | CE18APersistence malformed/duplicate/overflow ordinals, temporary/corrupt/unknown files, exclusive read denial, foreign profile | PASS explicit refusal with original artifacts retained |
| S12 | CE18APersistence all SaveWriteStage, readback mutation, unknown outcome and retry | PASS injected faults on actual filesystem; OS kill/power-loss NOT_RUN |
| S13 | CE18APersistence exclusive writer/stale coordinator and foreign profile | PASS locked handle and sequential competing writer; simultaneous OS processes NOT_RUN |
| S14 | CE18APersistence rotation4, cleanup stages, corrupt backup preservation | PASS three compatible verified generations; confirmed publication survives cleanup failure |
| S15 | CE04Effect strict DTO/reference/effect/event cases; CE12Persistence invalid damage; CE13Progress invalid marker; CE18APersistence checksum/negative state | PASS addressed validation cases; dedicated >32MiB file-size case NOT_RUN |
| S16 | CE18APersistence HistoricalDevelopmentMarkerCannotAuthorizeReplacingIncompatibleProfile | PASS storage/coordinator no replacement, marker/bytes retained; no interactive NewGame UI run |

These are composed contract checks, not a claim that every mechanics case was separately combined with every fault stage. Device filesystem durability, process-kill, UI startup and oversized-file case remain explicit limits. Actual user save directories were never read or modified. All test-created temporary directories have unique prefixes and guarded cleanup.

## Other scope

Production content compilation/ID references, bosses/gates/compression/Overkill, P001–P025 effects, I001–I004, terminal Boss4 and first/later choices were checked in targeted CE12/CE04–CE11/World/Reset/Architecture groups. Full route Progress checks use controlled clear inputs and do not prove natural D280 reachability or balance. No old save migration added.

NOT_RUN: full suite, Play/native/device/UI acceptance, real SDK, performance, physical restart/power loss, mass campaigns (separate CE21). Missing icons/worldCamera remain presentation work. No merge/push performed by this executor.
