# Reset economy — initial calibration

**Status:** proposed numerical baseline v0.1, 2026-10-08. Analytical checks only; not a recovered Idle Superpowers formula, not an approved final balance or runtime implementation.

**Superseded numerical proposal:** use [Reset Formulas and Forecast v0.2](03_Reset_Formulas_and_Forecast.md), dated 2026-10-09, for the complete current proposal. This file preserves the initial arithmetic pass and its results; its "still open" statements are historical where v0.2 now specifies a rule.

The owner requested a starter formula backed by internal calculations and reserved gameplay bot tests for a meaningful playable version. This document supplies a reproducible starting point without claiming a simulated game session.

## Inputs and payout

Let `D` be the highest **credited reference-equivalent depth in this run**. It is not the account's historical record, number of repeated kills, time played, remaining EXP or a selected uncompleted destination.

For Location 1 use already-earned normalized progress `P`:

```
D = floor(1 + 69 * P / 100)
```

Later Locations must author their depth mapping explicitly. Values above 70 below are mathematical probes, not new authored Locations. Boss gates still constrain actual access to later progress.

Proposed reset availability: first unlock at `P = 72` (`D = 50`), persist that access afterward. This is after the initial build decisions and before the first Boss. It is our calibration choice, not a confirmed reference unlock. On later runs resetting below D=50 gives zero currency; an account record cannot be reused to collect the old payout at the start of a run.

```
BaseResetReward(D) = 0                               if D < 50
BaseResetReward(D) = 10 * 10^((D - 50) / 50)          otherwise
ResetReward = floor(BaseResetReward(D) * ResetMulti)
```

`ResetMulti` starts at 1. The starter Collection C003 adds its earned factor. It excludes EXP modifiers, carried gear value, ordinary kill counts and unimplemented Challenges. Evaluate earned modifiers from the pre-reset state once; commit reward and reset together. Resetting again cannot replay the previous reward.

Equal reached depth and multipliers produce the same reward on repeated runs. Farming can help reach a new depth or earn a Collection modifier but does not add currency directly. This retains a continuous repeatable loop.

The x10 per 50-depth rule gives aggressive currency growth while leaving cheap repeated upgrades and very expensive build control in different price ranges.

| Reached depth D | Reset points, multiplier 1 |
|---:|---:|
| 50 | 10 |
| 60 | 15 |
| 70 | 25 |
| 100 | 100 |
| 120 | 251 |
| 150 | 1,000 |
| 170 | 2,511 |
| 200 | 10,000 |
| 250 | 100,000 |
| 300 | 1,000,000 |

## Prices to evaluate alongside the formula

`n` is the number of purchases already owned in that upgrade; each price below is for purchase n+1. These are candidate economic anchors, not authorization to activate every upgrade before its effects and unlock rules are authored.

| Upgrade | Candidate next price | Candidate effect |
|---|---|---|
| EXP Multi | `ceil(10 * 1.5^n)` | Total factor `1.5^n`, initially 1 |
| Individual STR/VIT/AGI/DEX purchase multiplier | `ceil(25 * 5^n)` | Total purchased-growth multiplier `1+n`, initially 1; independent per stat |
| Stage Compression | `ceil(250 * 50^n)` | `n` fewer ordinary battles per Stage; n=0..9 |
| Portable Powers | `10,000 * 100,000^n` | Capacity n, initially 0 |
| Portable Equip | `ceil(1,000 * 10^n)` | Chance curve still needs specification; do not invent it from one screenshot |

Cheap EXP and stat-purchase upgrades are candidates for access after the first reset. Compression/unresolved late-upgrade unlocks still require a progression route. C002 tier 3 proposes access to Portable Equip. No refund/respec economy is introduced here. Purchase application timing is still a separate open rule.

Cost ratios 1.5 / 5 / 50 / 100,000 / 10 are listed by the community [Time Energy Upgrades table](https://idle-superpowers.fandom.com/wiki/Time_Energy_Upgrades). Base prices and effect steps above are our hypotheses. Conditional reconstruction: S12 shows portable capacity 5 and next price 100 Oc (=1e29); combining that with the wiki's x100,000 price step gives a first price of 1e4 if no other price modifiers apply. It is evidence for a candidate, not proof of the original full curve.

First Portable Power costs as much as 400 base D=70 resets if the player saves everything and never advances. The intended route is to expand the Power pool and reach deeper content through multiple runs, not repeat the first Boss 400 times. A D=200 run pays 10,000 before spending, while the second portable costs 1e9. Exact unlock timing remains to be checked with bots; this price alone cannot prove a minimum number of resets for an unusually deep first run.

## Ordinary-battle compression: proposed remaining detail

Owner-confirmed rule: fixed Boss encounters always remain; only ordinary progress battles between stages are reduced. In older docs/code, `encounter` can also mean an ordinary battle simulation object. That internal name does not make it a fixed Boss encounter.

For the existing ten ordinary reward/difficulty slots within one Stage, propose:

```
R = max(1, 10 - compressionLevel)
SourceSlot(i, R) = ceil(10 * i / R), i = 1..R
```

Examples: R=5 uses slots 2,4,6,8,10; R=2 uses 5,10; R=1 uses 10. This fills the remaining D15 profile-selection ambiguity as a **proposal**. It does not skip any Boss or give rewards/Collection credit for omitted ordinary battles. The existing final-profile repeat farm and normalized milestones remain unchanged. Owner clarification fixes boss preservation but does not itself select this numerical profile mapping.

## Reproducible checks and limits

Run from repository root:

```
node Docs/Economy/Tools/reset_calibration.mjs
```

The script checks payout boundaries and monotonicity, x10 growth allowing integer rounding, first-purchase affordability, delayed portable affordability, and ordinary-slot ordering. It prints independent EXP-only spending examples, faster/slower currency curves and the no-farm EXP exposure under compression. Each spending row starts with a fresh balance; it is not a simulated sequence of runs.

These checks do not validate combat survivability, reachable depth, TTK, time to reset, Power-pool breadth, retained-item luck, offline farming strategies or endgame large-number behavior. The script uses JavaScript numbers only for bounded analytical examples; production currency must keep the project's large-number representation.

### Observed analytical results — 2026-10-08

- Final execution passed all 895 bounded arithmetic/invariant checks. A large-price comparison uses relative floating-point tolerance; it is not an exact large-integer test.
- D=50 pays for one EXP upgrade (x1.5); D=70 pays for two sequential EXP upgrades (x2.25), or one stat-purchase upgrade (x2 for that stat's purchased growth).
- Ten D=70 resets without spending yield only 250 points, below the first portable's 10,000. This verifies a price separation, not actual time-to-portable.
- At D=200, alternative reward growth periods of 35 / 50 / 75 give 193,069 / 10,000 / 1,000 points. Pacing is highly sensitive to this parameter; bots must evaluate it against reachable depth.
- With the proposed ordinary-slot mapping, 10 / 5 / 1 fights per Stage yield approximately 193,576 / 98,128 / 21,605 EXP over Location 1 without farming, Boss rewards, gear or Power bonuses. Compression cuts compulsory EXP as intended; it is not a free speed multiplier with identical rewards. The existing fixed Boss remains outside this sampling calculation.
- Finishing both starter EXP Collection tracks gives x1.348 EXP; all Boss Collection tiers give x1.346 reset reward. These factors do not overwhelm the proposed first reset purchases by themselves.

Bot playtesting is deferred until a meaningful playable version exists. Its job is to choose among fast resets, deeper pushes and targeted farming, measure time per useful purchase, and expose degenerate loops. Do not lower portable prices merely to demonstrate carryover within the first tiny content slice.
