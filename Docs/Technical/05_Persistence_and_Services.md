# 05 — Persistence, offline progression and service integration

**Status:** §5 implemented in R10.4 (2026-10-31), accepted and merged into dev (`465145c`). Other service/migration sections remain capability contracts unless explicitly implemented.
**Sources:** Architecture Requirements §2, §4, §31–34, §38, §45; owner decisions A01–A13 in document 02.

Current R13 implementation: Schema5 / Rules2 / Numeric2 / RNG1. Supported Schema3/4 snapshots migrate through a verified generation, retaining the R12 transition. Shop purchases and ad outcomes use the same save transaction and generation recovery. See [R13 baseline](R13_Implementation_Baseline.md); real payment/ad providers are not connected.

R14 extends this baseline to Schema6 / Rules3 / Numeric2 / RNG1. Carry selection and the temporary slot are run-owned and saved in the same snapshot. Legacy equipment levels greater than zero are incompatible; zero-level Schema3–5 profiles retain the verified R12/R13 migration chain and account rights. See [R14 compatibility boundary](R14_Implementation_Baseline.md).

## 1. Operating modes

| Mode | Authority | Required integrations |
|---|---|---|
| Initial local game | Local session and durable save | Bundled content, local storage, local time; no login/backend dependency |
| Development build | Same local contracts plus diagnostic tooling | Development-only save import with validation and provenance marking |
| Future connected game | Server validates accepted progression; exact protocol to be specified | Authentication, authoritative revisions/time, cloud persistence, content delivery |

Connected mode is not merely local mode with a login screen. Loss of connectivity must be an explicit application state; do not silently keep granting trusted progression locally. Handling brief disconnects, prediction and reconciliation belongs to the server implementation phase. The owner has not requested permanent offline play after server introduction.

Offline farming means rewards for time away from the game. It remains compatible with mandatory connection when the player returns.

Current delivery uses client-side computation for every implemented feature (A13). The future connected row is an integration direction only, not authorization to implement server combat now or a settled client/server authority split.

## 2. External ports

Define these interfaces in Application; implementations live in Infrastructure:

| Port | Contract |
|---|---|
| `ISaveStore` | Read candidate slots; commit immutable snapshot bytes; return durable commit result |
| `ISaveCodec` | Encode/decode typed DTOs with format/version limits, no arbitrary runtime types |
| `ISaveMigrator` | Upgrade a validated old DTO through ordered schema migrations |
| `IContentProvider` | Load a specific immutable catalog version; verify manifest and supported schema |
| `IWallClock` | UTC reading plus trust/source metadata; never simulation time |
| `IMonotonicClock` | In-session elapsed time, unaffected by wall-clock adjustment |
| `IProgressAuthority` | Submit intent/batch, obtain accepted revision/result; local adapter initially |
| `IAccountService` | Future authentication and local-profile linking; absent before account phase |
| `ITelemetrySink` | Bounded best-effort diagnostic/event export, no gameplay authority |

Ports use typed success/failure results, cancellation and explicit operation IDs where retries can duplicate effects. Storage/network operations do not run from inside the combat kernel. Do not block Unity's main thread on network I/O.

## 3. Snapshot envelope

```text
SaveEnvelope
  formatId
  schemaVersion
  gameBuildVersion
  simulationRulesVersion
  numericFormatVersion
  rngAlgorithmVersion
  contentVersion + mechanicalContentHash
  profileId + runId
  snapshotId + stateRevision + storageGeneration
  savedAtUtc + timeSource
  payloadLength + integrityChecksum
  payload
```

The checksum detects corruption; it is not anti-cheat evidence. JSON integers beyond common parser-safe numeric ranges and RNG machine words should be encoded as documented strings or fixed binary/text representations, not passed through lossy floating-point parsers.

Payload contains AccountState, RunState, CombatState, session metadata and offline accounting state. Store explicit discriminators for effect/behavior variants. Never store assembly-qualified type names, object-reference graphs, delegates, coroutines, Unity InstanceIDs or scene object paths.

## 4. Full combat restoration

The saved state must include:

- All actors: instance/definition IDs, faction/owner, HP, life state and relevant resources.
- Active encounter ID, composition, spawn counters, completion state and reward shares/claims.
- Hero combat continuity state, active targets and stable actor ordering.
- Attack readiness, clock origins/revisions and pending scheduled attacks.
- Buff/debuff instances, source identities, independent stack expirations and cooldowns.
- Boss behavior state, entered time, counters (including Fortify break progress) and pending transitions.
- Simulation time, scheduler sequence, pending durable scheduler entries and instance allocators.
- Every gameplay RNG stream's state and algorithm version.
- Pending Power offers and any generated-but-not-yet-presented results in their owning run state.

Do not save derived stat caches; rebuild them against the active catalog and compare invariants. On unchanged content/rules, restore exact continuation; on an update, first apply the rebase transaction in §6. Persist the long-lived scheduler as typed entries with IDs and stable ordering, or deterministically reconstruct it from stored state using the same keys. Choose one representation per event family; never save and independently regenerate duplicates.

Transient reaction queues must be drained to a safe transaction boundary before capture. If a work budget yielded mid-action, resume later or retain the previously committed durable snapshot. No partially applied HP change may be captured without its associated reward/trigger state.

On restore, validate actor references, unique instance IDs, effect support, nonnegative durations where required, scheduler time bounds, ledger consistency and state/content compatibility before activating the session. Recreate visuals from state; do not replay old VFX as gameplay actions.

## 5. Durable local commit — R10.4

The production path is calculation/command → immutable safe-point snapshot → `UnityJsonSaveCodec.Encode` → decode/validate → `SaveCoordinator.SaveSnapshot` → temporary write → read-back validation → publication → confirmation → UI success. One snapshot includes the effect, counters, claims/receipts and RNG. R12 must reuse this path for its future wallet and achievements; it must not write a separate currency file.

### Files, identity and ordering

- Three **verified generations of one profile**, not three characters: `save-{positive Int64 ordinal:D20}.bin`. Existing compatible filenames and JSON bytes remain readable; there is no gameplay or container version bump. Ordering uses parsed ordinal, never timestamps. Duplicate/invalid generation ordinals fail explicitly.
- A new candidate is `save-{ordinal}.bin.tmp-{guid}` in the same directory. It is never a load candidate, even when complete. One/two successful saves produce one/two generations; no copied fake backups.
- Each coordinator serializes calls. `FileSaveStore` holds an exclusive `save-writer.lock` file handle across preflight/write/publication/rotation, including across separate store instances/processes. Lock contention fails explicitly; it does not silently interleave writes. The handle is released by disposal/process exit; the lock file is not itself a profile.
- Before writing, compare the currently read candidates with those observed by the coordinator, then repeat this comparison under the file lock. A changed head, stale revision or mismatched profile requires recovery instead of overwriting another writer. Same-revision view checkpoints are allowed; command identity and revision remain inside the exact bytes.
- Mixed valid profile IDs are an explicit recovery error. A coordinator pins the profile after save/restore; callers with a known identity can supply `expectedProfileId`. On a fresh local launch without an external identity, identity comes from the saved profile; replacing every local file is outside local anti-rollback guarantees.

### Write and publication protocol

1. Encode the immutable snapshot and decode it with the active catalog/versions. Validate DTO invariants, including nonnegative EXP, Reset state, IDs, counters, receipts and RNG. Check profile/revision; invalid state creates no candidate.
2. With the exclusive writer handle, recheck disk candidates. Choose max surviving published ordinal +1 (checked overflow). Existing published files are never overwritten.
3. Create a unique temp with `CreateNew`, write bytes, `Flush(true)`, close. Reopen it; require exact length/byte equality with the intended encoded snapshot and successful decode/version/profile/invariant validation. Checksum alone is insufficient.
4. Publish with one same-directory `File.Move(temp, final)` to a previously absent name; no delete-current/copy-overwrite sequence. Read and validate the published bytes again.
5. Retain the three newest verified generations. Only now delete older verified generations. Corrupt/incompatible artifacts and leftover temps are preserved as evidence, not counted as verified backups. Cleanup/access failure can temporarily leave more than three files and is retried by later commits; it cannot revoke a confirmed commit. Temp cleanup is not automatic, so repeated failures can accumulate artifacts.
6. Confirm the newest published bytes match the intended snapshot before returning success. Only then publish command/UI success. Gameplay versions remain **Schema3 / Rules2 / Numeric2 / RNG1**, container `IBM.LocalSave.JSON.v1` unchanged.

`Flush(true)` requests flushing intermediate file buffers ([.NET contract](https://learn.microsoft.com/en-us/dotnet/api/system.io.filestream.flush?view=netframework-4.8)). The [.NET Move contract](https://learn.microsoft.com/en-us/dotnet/api/system.io.file.move?view=netstandard-2.0) does not promise universal crash durability. R10.4 uses same-directory immutable publication and read-back; directory metadata fsync is not provided by this portable adapter. Windows/Unity Editor fault-injection results do not establish Android/iOS, IL2CPP, filesystem/controller or physical power-loss guarantees. No copy/delete fallback claims atomicity.

### Recovery and ambiguous commit

| Fault/state | Published selection and operation |
|---|---|
| Before temp creation | Previous verified generation; intended operation not committed. First write fails explicitly; only a lock file is still an empty store. |
| During write / after flush / before verification | Partial/complete temp retained but ignored; previous generation selected. With only temp artifacts, startup reports recovery failure, not a new profile. |
| After validation / before move | Same: verified temp is not published or activated. |
| Move fails or destination is incomplete | Read disk before deciding outcome. Previous valid generation can be recovered; unexpected new bytes require explicit recovery, never blind retry. |
| After publication, exception before return | If newest bytes equal the intended validated snapshot, commit succeeded; keep the applied state and return success. Operation marker prevents replay. |
| Exception with unchanged published candidates | Known uncommitted attempt; propagate failure and roll back the command draft. A same-process retry is allowed. |
| Read/access failure or neither previous nor intended bytes | `SaveRecoveryRequiredException`, coordinator/session latch; no success and no further writes/commands/combat advancement from the uncertain session. Restart/explicit restore into a new session resolves authoritative state. |
| Rotation/cleanup failure | New verified commit remains successful; extra old files survive. |
| Corrupt/missing latest generation | Select newest structurally valid supported generation; preserve corrupt evidence. Later operations may be lost with that rollback. |
| Newest integrity-valid unsupported version/format | Compatibility error, no fallback to an older supported snapshot, no deletion/new profile. Unsupported older generations below a newer supported head remain evidence. |
| Different profile, all invalid, unknown generation name | Explicit recovery error; preserve originals. |
| Missing directory/no payload artifacts | New profile is allowed; failure of its first save is explicit. |

Errors reading candidates are never silently skipped as corruption or interpreted as an empty profile. `HasExistingProfile` includes temps/unrecognized files; `GameRoot` uses it for new-profile vs restore selection. The existing development epoch deletion helper is not a recovery/migration API and is not called by runtime startup.

`SaveCoordinator` compares exact expected bytes, which include revision, operation IDs, receipts and RNG, after any `Commit` exception. It does not infer commitment merely from a checksum, file existence or operation ID alone. On unresolved outcome `GameSession.ExecutePersisted` quarantines the tentative session with a recovery latch rather than blindly rolling it back and continuing. `GameRoot` stops advancement/new commands; no successful result event is emitted. Recovery creates a fresh `GameSession` from `RestoreOrThrow`; the quarantined instance must not be reused.

Ordinary/deferred purchases use this same boundary. For gameplay/offline checkpoints, failed writes block later commands/advancement until the pending checkpoint can be retried, and combat/UI result events follow the save. A lost visual event on a failed checkpoint is not replayed as a gameplay action. No infinite business-operation log, second reward authority or new receipts are introduced.

### Shared API and scope

- Business code: `SaveCoordinator.SaveSnapshot` or `Save(GameSession)`; commands: existing `GameSession.ExecutePersisted`; deferred Reset: existing `AdvanceResetPurchaseCalculation(..., persist, ...)`.
- File adapter: `IVerifiedSaveStore.CommitVerified(bytes, validate, preflight)` performs serialized verification/publication. Its legacy raw `ISaveStore.Commit` is a byte-storage primitive for adapters/tests, not the business API; domain validation belongs to the coordinator/codec callback.
- Restore: `HasExistingProfile`, `RestoreOrThrow`, `RecoveryRequired`; optional expected profile identity. Unresolved state requires reload before further operations.
- R12 extension: existing `ISaveCompatibilityHandler` pure transform, then validation and a **new** verified generation before activation. R12 owns its schema transition, new fields and retroactive accounting. R10.4 adds no Numeric1/Rules1 migration or R12 wallet/time/UI.
- Local generations cannot recover deletion/corruption of all copies, device failure or intentionally rolled-back files. They do not preserve operations that never committed and are not external anti-cheat evidence.

Evidence: [R10.4 history](../UI/Verification/R10.4-Baseline.json), [latest unique results](../UI/Verification/R10.4-Baseline-Latest.json), [report](../Правки/Reports/R10.4.md). All real-file tests use isolated temporary directories; user saves/persistentDataPath were not inspected. Physical process termination/power loss and device testing were not performed.
## 6. Migrations and content compatibility

Current R10.4 delivery rejects unsupported historical Numeric1/Rules1 profiles; no migration is activated by default. The older Collections compatibility description below is historical capability, not authorization to apply it to current profiles. Future R12 must explicitly supply and test its own transition through the shared verified-generation path.

Collections schema 2 (2026-10-29) adds account-owned `collectionClaims` (the last consecutively claimed tier for each stable C001–C008 ID). `collectionCounters` remain lifetime totals; reached tiers are derived from authored thresholds. Both survive `StartNewRunCommand`; offline settlement changes counters only. Claims are committed through the session and immediately saved by the production UI port. Claimed effects without an implemented consumer (C003 reset multiplier, C002 tier-3 Portable Equip) remain saved and must not be issued a second time when that consumer ships.

`CollectionsSaveCompatibility` accepts schema 1 only with identical content/mechanical/rules/numeric/RNG versions and zero/empty legacy counters. The actual schema-1 runtime never advanced Collection counters or applied their rewards, so it migrates to empty claims without inventing past rewards. Nonzero legacy counters are ambiguous and preserve the original save with an explicit incompatibility diagnostic; no earned/claimed mapping is guessed. A future legacy source that actually issued Collection bonuses needs a source-specific mapping before migration.

Migrations are pure ordered transformations `N -> N+1`, with fixtures for each supported version. Work on a copy, validate the result, then persist as a new generation. Keep the original until the migrated generation is verified.

Distinguish:

- Save schema change: structural DTO migration.
- Content change: IDs, balance coefficients and effect definitions.
- Simulation rules change: ordering, interpretation, RNG consumption or algorithm behavior.
- Numeric/RNG representation change: dedicated conversion or explicit compatibility handling.

The owner permits recalculation under updated balance (A11). Save the original content/rules version for provenance, then rebase the full fight to the currently supported version in one transaction. There is no requirement to finish an old fight under its old balance or ship old rule engines solely for that purpose.

Load/update sequence: decode original snapshot -> migrate structural DTOs -> resolve current IDs/definitions -> transform affected state through a versioned compatibility handler -> rebuild derived stats and scheduler -> validate -> commit a new save generation -> activate the session. Keep the original generation until the new one is verified. Never activate a mixture of old and new calculated state.

The compatibility handler explicitly accounts for HP/MaxHP relationships, changed attack rates, effect magnitudes/durations, boss phase variables and removed definitions. Current PvE game design preserves HP percentage when MaxHP changes. A future rules version may supply a different explicit transformation if needed. A release changing those semantics must supply its transformation. If no valid handler exists, preserve the save and report incompatibility instead of resetting the fight or compensating arbitrarily. Existing rolled items, offers and already-granted rewards are not rerolled by the load pipeline.

Missing presentation data may use a placeholder. Unknown mechanical IDs are quarantined with diagnostics; automatic deletion, item compensation and Power replacement require explicit migration rules. Unsupported required effects must not run as no-ops.

Remote content later uses download -> integrity/schema/reference validation -> staging -> explicit activation with the same atomic rebase boundary. Never mutate a catalog in place during a fight. Keep the last valid bundle if a candidate fails. Signatures/TLS and trusted manifests belong to the future delivery implementation; content authenticity does not validate player progression.

## 7. Offline calculation contract

Approved behavior: preserve the active fight without advancing its combat timers; calculate separate farm rewards from an eligible completed normal Stage; resume the saved fight after return. Do not spend EXP, choose Powers, equip gear or push new progression automatically.

Authoritative game-design source:

`Docs/Economy/01_Offline_Farming.md`

Baseline design constants:

```
MaxOfflineTime = saved departure cap from shop: 3/4/6/8/10/12 hours
OfflineEfficiency = 0.50
MinOfflineEncounterTime = 60 seconds
```

The offline model intentionally does **not** inspect or estimate:

- combat DPS;
- survivability;
- deaths;
- enemy count;
- encounter composition;
- Boss phases;
- proc frequency;
- AoE efficiency.

Offline value is driven by the selected completed Stage's normal reward profile. The evaluator only determines virtual clear entitlement.

Data contract:

```
OfflineRequest
  operationId, profileId, baseStateRevision
  absenceStart, absenceEnd, timeSource
  farmingAssignmentId, catalog/rulesVersion
  permanentModifierRevision
  offlineRngState
  residualClearProgress

OfflineClearResult
  eligible
  eligibleSeconds
  effectiveOfflineEfficiency
  virtualClears
  newResidualClearProgress
  modelVersion
  validityReason

OfflineRewardPlan
  operationId, baseStateRevision, accountedThrough
  rewardEntries, rolledItemInstances, progressFacts
  nextOfflineRngState, modelVersion, catalogVersion
```

The first implementation formula is:

```
EligibleSeconds =
min(max(AbsenceSeconds, 0), MaxOfflineTime)

EffectiveOfflineEfficiency =
clamp(BaseOfflineEfficiency × OfflineEfficiencyModifier, 0, 1)

ClearProgress =
PreviousResidual
+ EligibleSeconds
× EffectiveOfflineEfficiency
/ MinOfflineEncounterTime

OfflineClears = floor(ClearProgress)

NewResidual =
ClearProgress - OfflineClears
```

At baseline:

```
OfflineClears per 6h (shop level 2) = 180
```

At future 100% efficiency:

```
OfflineClears per 6h (shop level 2) = 360
```

The 60-second minimum therefore remains the maximum offline clear rate unless game design explicitly changes it.

Target eligibility/fallback:

1. explicit eligible completed normal Stage selected by the player;
2. current completed Stage when Auto Push is OFF;
3. highest completed normal Stage accessible in the current run;
4. otherwise no offline farming.

Bosses are never offline farm targets.

The planner reuses the Stage's normal reward definitions. It may resolve:

- EXP;
- procedural gear;
- rarity;
- named-item drops;
- future resources;
- future Collection progress;
- future passive achievement progress.

Use the dedicated offline RNG stream.

Do not create special reduced offline loot tables unless design explicitly introduces them later.

Reward modifiers that already existed when the absence began may apply according to their normal eligibility rules. Rewards earned during the absence do not modify later virtual clears from the same absence.

The evaluator must retain fractional clear progress so splitting one absence into several application sessions cannot repeatedly lose or duplicate entitlement.

Apply a reward plan only to the matching revision/assignment, atomically with its RNG state and `accountedThrough` cursor. Retrying the same operation returns the stored result rather than rolling again.

When offline traversal advances the run, replace the encounter and preserve its simulation time. Run-level power charges use that clock for recent kills and Feast expiries. Resume combat at the saved simulation time, without adding elapsed wall-clock time.

Acknowledging the Offline Rewards UI is separate from granting the rewards. Dismiss/reopen cannot grant twice.

If offline gains unlock permanent effects, those effects activate only after the offline reward transaction. They do not retroactively alter the same offline period or the frozen combat state.

Local elapsed-time handling clamps negative elapsed time to zero and records suspicious wall-clock changes diagnostically. No local algorithm can establish trusted elapsed time against a user-controlled device. In connected mode, use server-accepted time and an idempotent server reward operation.

## 8. Accounts, server and trust transition

Before accounts, keep a stable local profile ID without pretending it is an authenticated identity. Cross-device recovery is deferred as instructed. A later account-link operation must explicitly resolve conflicts; do not sum currencies or merge two active runs as a default.

Prepare an intent-based authority boundary and versioned command/event definitions now. Do not build a pretend anti-cheat system by signing client values with a secret embedded in the app.

Connected-phase specification must define:

- What the server computes, replays, validates or accepts within limits.
- Authenticated operation IDs, expected revisions, replay protection and durable reward/entitlement records.
- Server time and seed ownership for trusted results.
- Validation of build source data before an arena snapshot becomes eligible.
- The fate of legacy local and development-imported profiles when entering the validated environment.
- Retry, timeout, reconciliation and content-version compatibility behavior.

These are deferred technical/security integration tasks. They do not require deciding arena game balance now. No server-side combat mandate is adopted in the current client-only phase. Future competitive validation must be specified before competitive release; a client result alone is not proof of legitimate progression. Combat hosting/replay and seed ownership are deferred with the server design.

## 9. Development import

Compile import entry points only in the editor/development build configuration. Validate size, schema, references and supported versions, then import through a staged save transaction with backup. Mark provenance as development-imported. Do not include an active import command or hidden UI bypass in release builds.

A future server must establish trust independently of a removable local marker. The marker helps development diagnostics; it is not security evidence. Public export/import and account recovery tooling are outside the current phase.

## 10. Validation obligations

Test save/load continuation, interrupted writes, corrupt latest generation, concurrent save ordering, unsupported future schemas, missing mechanical IDs, migrations and offline retries. Verify application background/foreground behavior on Android/iOS during the mobile integration phase. Do not claim that editor-only persistence tests validate mobile termination behavior.

Distinguish same-version continuation tests from updated-balance rebase tests: only the former expect the old future combat result. Rebase tests verify the supplied transformation, current-version consistency, no rerolls/duplicate grants and recovery after interruption. Offline evaluator tests use formula fixtures and assert that no combat runner is invoked; those fixtures do not define production balance.
