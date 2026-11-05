# Starter Collections

**Superseded 2026-11-05:** CollectionRules v4 replaces C001–C024 with 33 approved tracks; C025 remains. Current rules: [owner decisions](../BalanceWeek/CollectionDecisions.md), [integration](../BalanceWeek/CollectionIntegration.md). The earlier formulas and IDs below are historical; do not combine their rewards with v4.

**November 2026 update:** [World and item package](../IterationNov/WorldItems.md) adds C013–C024 and moves C005–C008 sources to Stages 1–5. The rules below document the earlier starter set.

**Status:** starter content connected to runtime; CollectionRules v2, 2026-10-31. Original selection: 2026-10-09. The owner approved one reward per tier and removed VIT from C002/3; the current rule and save policy are specified below. Numbers are our calibration, not copied reference tables.

## Reference and scope

Use the tiered permanent-reward pattern in [the screenshot audit](../References/IdleSuperpowers_Screenshots_2026-10-08.md), S03–S05. The wiki [achievement list](https://idle-superpowers.fandom.com/wiki/Achievements), [Ouch](https://idle-superpowers.fandom.com/wiki/Ouch) and [Strong](https://idle-superpowers.fandom.com/wiki/Strong) confirm several kinds of counters, successive thresholds, permanent rewards and selected Power unlocks. These pages were accessible through search on 2026-10-08, although some direct page requests failed.

Our starter set gives farming targets to the existing first Location. It does not import the full achievement system or add a resource inventory, crafting or Slayer. Existing Progress/stat/Damage Taken unlocks keep their own rules and rewards; do not award them again as Collections. In particular, P025's existing 10,000 Damage Taken unlock is unchanged.

## Eight authored tracks

**Owner rule, 2026-10-31: one tier completion grants exactly one reward.** Different tiers of the same Collection may grant different kinds of reward. A tier may grant a stat factor or unlock a feature, never both. C002 tier 3 grants only the Equipment Carryover purchase unlock; its former VIT factor is removed. C002 tiers 1, 2, 4 and 5 keep their existing VIT rewards. This supersedes the earlier combined reward below and in historical implementation reports.

All thresholds are lifetime totals, not additional amounts to collect after each tier. Tier numbering is 1–5 unless stated otherwise.

| ID / working name | Qualifying event | Thresholds | Reward at tier t | Offline |
|---|---|---|---|---|
| C001 — Goblin Outskirts / Зачистка окраин | One successfully cleared ordinary battle in Location 1, including repeat farms and the Hobgoblin Elite; excludes the fixed Boss | 10 / 100 / 1,000 / 10,000 / 100,000 | Multiply permanent EXP income by `1.01^t` | Yes, one credit per eligible virtual clear |
| C002 — Hobgoblin Guard / Страж лагеря | One cleared Stage-8 Hobgoblin Guard battle; counts clears, not item drops | 1 / 10 / 100 / 1,000 / 10,000 | Tiers 1, 2, 4, 5: VIT × `1.01^t`. Tier 3: only unlock Equipment Carryover purchases | Yes, only when the selected eligible farm profile is the Hobgoblin Guard |
| C003 — Goblin Chieftain / Победитель вождя | First rewarded kill of the fixed Goblin Chieftain in each run | 1 / 3 / 10 / 30 / 100 | Multiply reset reward by `1.02^t` | No; bosses are not offline targets |
| C004 — Equipment Finds / Оружейный запас | Each newly generated and awarded gear instance, procedural or named | 10 / 100 / 1,000 / 10,000 / 100,000 | Multiply permanent EXP income by `1.01^t` | Yes, actual awarded item instances only |
| C005 — Hobgoblin Bulwark / Бастион хобгоблина | First acquisition of item definition I001 | 1, one authored tier | Permanent VIT x1.10 | Yes, if I001 actually drops |
| C006 — Quarry Sigil / Печать карьера | First acquisition of item definition I002 | 1, one authored tier | Permanent EXP x1.05 | Yes, if I002 actually drops |
| C007 — Scout Charm / Талисман разведчика | First acquisition of item definition I003 | 1, one authored tier | Permanent EXP x1.05 | Yes, if I003 actually drops |
| C008 — Warden Heart / Сердце хранителя | First acquisition of item definition I004 | 1, one authored tier | Permanent VIT x1.05 | Yes, if I004 actually drops |

C002's tier-3 unlock is the selected replacement for a Challenge-dependent access route. It grants access to buy retention, not a free retention level or guaranteed survival. Retention prices and roll details are in the reset formula specification.

I001–I004 remain ordinary run items with named identities. Permanent Collection records/rewards do not turn physical items into items from the future special-buff system. C001/C002/C003 keep their Location-1-specific sources; C004 counts awarded equipment from all four Locations.

## Counter rules

- A credited clear counts once, after the normal successful-clear/reward transaction. Leaving a battle unfinished, merely damaging an enemy, death and reloading do not grant a clear.
- A six-enemy fight still grants one C001 clear. C001 and C002 may both advance for a qualifying Elite clear: this is intentional overlap between two different tracks.
- A boss grants C003 at most once per run under the existing boss reward rule. Starting another run makes a new boss clear eligible; navigating back in the same run does not.
- C004 counts separate awarded instances. A procedural item and independent named drop from one battle count as two. Moving, equipping, retaining, locking or loading an existing item does not count as acquisition.
- C005–C008 are keyed by item definition, not instance. The second copy adds no discovery progress/reward; it is still usable run gear and advances C004 once.
- No kill/damage simulation is invented offline. Only the awarded virtual-clear and item results advance eligible tracks. Offline gains do not advance C003 or any existing live damage/stat achievement by pretending attacks occurred.
- All counters, earned but unclaimed tiers, and claimed tiers persist through reset, including when run equipment is lost.

## Reward math and grant timing

Each row's reward is the **new factor granted for that tier**, not the total track factor. For C001, completing tiers 1–3 gives `1.01^1 * 1.01^2 * 1.01^3 = 1.01^6`.

For claimed tier k, track factors are:

```
C001_EXP = C004_EXP = 1.01^(k*(k+1)/2)
C002_VIT = 1.01^(k*(k+1)/2 - (3 if k >= 3 else 0))
C003_Reset = 1.02^(k*(k+1)/2)
C005_VIT = 1.10 if claimed, otherwise 1
C006_EXP = C007_EXP = 1.05 for each discovered item, otherwise 1
C008_VIT = 1.05 if claimed, otherwise 1
```

Each track's factor multiplies the relevant existing independent sources. Do not multiply the full accumulated factor again whenever a counter changes. At five tiers, a 1.01 track contributes about x1.161 and C003 about x1.346. Both EXP tracks together give about x1.348. This is intentionally a small first content set, not an endgame ceiling.

VIT rewards participate in the existing permanent primary-stat multiplier layer before derived HP/Block/Regeneration. Existing live-stat transition rules preserve HP percentage; they do not create a free full heal.

Collection rules v2 changes the reward at C002/3. By explicit owner decision, this development version does not migrate v1 saves: they are incompatible and may be deleted to start fresh. New saves write rules version 2; schema 3 is unchanged. Do not silently load v1 combat/bonuses under the new rules.

Progress advances automatically; a single gain can cross several thresholds even while earlier rewards remain unclaimed. Each reward is claimed manually once in ascending tier order, through Claim or Claim All (all Collections, independent of filter). Only claimed rewards apply permanent factors or unlocks. First calculate the battle payout with its existing modifiers, then credit progress. Claiming never repeats the triggering payout or changes a saved Power offer.

Offline reward calculation uses the snapshot of applicable multipliers at the start of the absence. Accumulate qualifying counters and expose crossed tiers as unclaimed on return, after calculating the entire absence; no new reward improves that absence retroactively. Claiming is a separate player action.

## Completion and future content

Keep the lifetime numeric counter after the last authored tier; show the track as completed only after its last reward is claimed (all thresholds reached with pending rewards remains claimable) and do not invent further rewards. C005–C008 retain their discovered flags. Future authored tiers may use accumulated totals, but must have explicit thresholds and reward definitions before granting anything.

These eight tracks exercise repeat farming, fixed bosses, gear acquisition, four unique discoveries, permanent multipliers and an upgrade unlock. No speedrun Collection is included initially: meaningful timing targets will come from later bot runs of the playable game, as requested by the owner.

## Validation to run with a playable build

Verify online/offline award deduplication, simultaneous multi-tier gains, retained gear not counting as a new find, and bosses granting once per run. Bots should then measure time to each tier, whether C002's unlock is a worthwhile farm target, and how much Collection bonuses change subsequent runs. These gameplay checks have not yet run.

## Runtime scope — 2026-10-29

C001–C005 consume the existing first-Location runtime transactions. C006–C008 remain visible authored tracks with sources explicitly unavailable in this version; Locations 2–4 and their items are not added by this screen. Tasks 6–7 connected the existing claimed C003 factor to reset quotes/payout and C002 tier-3 access to Portable Equip purchases/retention. These consumers read prior claims without reissuing rewards. The Collection summary includes these connected effects without a deferred-effect label, separately from EXP/VIT; access grants no free retention level. Task 8 verifies the queue acquisition boundary, claims, codec and confirmed reset; see the [current screen contract](../UI/09_Collections_Screen_Implementation.md).
