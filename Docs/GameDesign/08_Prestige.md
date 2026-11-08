# 08 — Reset & Permanent Upgrades

**Status:** Selected v1 design; rules finalized under the owner's delegated completion task. Numerical tuning still requires gameplay validation.  
**Date:** 2026-10-09

## EXP tuning — 2026-11-05

The current implemented reset-EXP and depth-EXP curves are defined in [Experience balance](../BalanceWeek/ExperienceBalance.md). This supersedes earlier numerical EXP growth proposals. The reset upgrade screen and gameplay payouts use the same calculation.

## Purpose and authority

Reset turns a temporary build into persistent progression and a new build attempt:

**Push / Farm → choose when to reset → earn reset currency → improve permanent upgrades → rebuild → return to the frontier.**

This document consolidates approved project rules from [Run & Progression](02_Run_Progression.md) and reference-equivalent upgrade behavior requested by the owner. It does not change combat or introduce the reference's shop, premium economy, Challenges, Blood or Universe Reset.

The [screenshot audit](../References/IdleSuperpowers_Screenshots_2026-10-08.md) is the evidence register. S11–S17 show Time Travel; S23–S28 explain its Challenge dependencies. A screenshot's current value/cost is an account observation, not an initial value or price formula.

The current [Reset Formulas and Forecast](../Economy/03_Reset_Formulas_and_Forecast.md) supplies all included upgrade formulas, prices, caps, access routes, effect timing and numerical experiments. [World and First Version](06_World_and_First_Version.md) selects these as initial v1 rules and supplies the four-Boss access chain. The [starter Collections](../Content/Collections.md) supply the early reward set. These are selected project rules, not recovered hidden reference formulas or validated Unity gameplay. Full-game bot tests still wait for a meaningful playable version.

## Reset availability and motivation

- Reset is voluntary after its progression unlock.
- No session timer, forced run ending or obligation to reset is introduced.
- A player can keep farming a weak run for useful permanent progress.
- The first reset should follow enough exposure to EXP spending, Powers, gear, farming and a meaningful wall to explain the trade-off.
- The first reset opens immediately after the last encounter of stage 1–7, before any clear on 1–8. The projected reward starts at 1 point after the first encounter of 1–2 and reaches 10 at the unlock. The wallet receives points when the player resets.
- The first reset permanently unlocks the Super Vitality-equivalent Power under the existing Power rules; unlocking a Power is separate from receiving it in a run.

## What persists and what resets

| State | Reset behavior |
|---|---|
| Collection progress and earned permanent rewards | Persist |
| PowerDex and permanent system unlocks | Persist |
| Purchased permanent reset upgrades | Persist |
| Reset currency balance | Persists; reset reward adds to it; purchases spend it |
| Discovered Locations and highest-ever progress | Persist |
| Current EXP and EXP-purchased primary-stat growth | Reset |
| Current Powers | Reset, except explicitly selected Portable Powers |
| Temporary modifiers and combat state | End with the old run |
| Current-run Stage / boss progression | Start at Location 1 / Stage 1; required bosses must be re-cleared |
| Run gear instances | Chance-based retention; roll independently for up to six equipped items and remove other run inventory |
| Future items from other mechanics with unique buffs | Separate later system; do not apply the run-gear retention policy by default; lifecycle and activation rules deferred |
| Selected offline farm target | Must be revalidated against the new run under the existing offline fallback rules |

This is a gameplay state boundary, not a new prescription for save-system implementation. Previously granted permanent rewards must not be re-granted merely because an account resets.

## Reset currency and reward

Working project term: **reset points / reset currency**. Reference name: **Time Energy**. The player-facing project name is not chosen yet.

Distinguish three values:

1. Currency currently owned by the account.
2. Reward available from resetting the current run.
3. Cost of the next permanent upgrade purchase.

S11 shows 627.82 Sx owned and +11.15 T for the proposed reset. The former is not the reward calculation's base and the latter is not an initial reward.

The reference description explicitly ties reward to the level reached. Its complete function is not visible. Write the unresolved relationship as:

```
ResetReward = RewardForReachedProgress(run, permanentRewardModifiers)
NewBalance = PreviousBalance + ResetReward
```

This abstract contract is specified numerically in [Reset Formulas and Forecast](../Economy/03_Reset_Formulas_and_Forecast.md): current-run high-water depth, the x10-per-50 reward curve, pre-reset Collection multiplier and floor rounding. That document also defines purchase timing. The original reference's exact hidden reward function remains unverified.

The screenshot set does not authorize awarding reset currency for every kill, awarding it offline, or copying daily/premium currency grants. Our offline specification remains in force.

## Refunding purchased upgrades

The Reset screen offers an upgrade refund for 10 crystals or a verified rewarded ad. The crystal option asks for confirmation. The refund clears all purchased RP upgrades and credits the sum of their rounded purchase prices. The current run continues with its existing gear, skills, and stage progress. Ongoing combat immediately uses the recalculated stats and recovery rate.

Death Regeneration appears immediately after the four primary-stat multipliers.

## Permanent upgrade catalog

The following table records selected project roles. The formula specification supplies complete unlocks/costs/effects. Unverified original-game internals do not leave these project rules undecided; runtime implementation remains separate.

| Upgrade family | Player benefit / rule | Status for our first complete loop |
|---|---|---|
| EXP multiplier | Improve combat and offline EXP | Available from the start; ×(1 + level), next price 10 × 2^level RP |
| STR / VIT / AGI / DEX purchase multipliers | Improve the amount received from the corresponding EXP purchase | Boss 1 access; ×(1+n) purchased growth, excluding initial base stats and gear |
| Choosable Powers | Offer more candidates when selecting a new Power | Permanent build-control upgrade; keeps one granted Power per choice |
| Portable Powers | Carry a chosen limited set of current Powers into the next run | Confirmed permanent reset upgrade; capacity is purchased progression |
| Stage Compression / Sublevels | Reduce mandatory encounters before advancing | Boss 2 access; R=max(1,10-n), fixed source sampling and Stage snapshot |
| Overkill | Transfer excess damage to the next target, then next battle | Boss 3 access; selected packet, mitigation and boundary rules |
| Overkill Limit | Increase maximum traversal from an Overkill chain | First Overkill purchase unlocks; counts additional ordinary battles |
| Portable Equip | Chance to retain run equipment through reset | Claimed C002/3; 40 levels, p=0.02*n, maximum 80%; guaranteed selections do not roll |
| Death Regeneration | Increase regeneration while downed | First reset plus downed record; ×2^n on existing downed regeneration |
| Stat Amplifiers | Strengthen scaling associated with primary-stat purchases | Boss 4 access; bounded exponent on purchased stat count |

Reference shop/economy upgrades are recorded, but deferred with the broader economy:

- Gold Multi and Passive Income;
- Restock Interval and Restock Cost;
- Equip Level and Equip Price.

Equip Level improves buyable equipment in the reference. Improving combat-drop items or permanent equipment-slot growth would be a project adaptation; neither follows automatically from that screenshot.

## Portable Powers

**Owner clarification, 2026-10-08:** the displayed five Powers are purchased progress on the supplied account. Five is neither a default grant nor a maximum. Portable Powers is one of the upgrades bought through reset progression.

The first portable is a late early-game goal, well beyond the first reset. PowerDex expands faster than portable capacity. Do not grant an early free portable or reduce its price to fit the one-Location test slice. Empty starter-offer interactions remain an edge case for later carryover testing, not a reason to block the first zero-portable runs. Price-based delay and eventual pool breadth must be checked in bot playtests; account PowerDex size alone does not guarantee an unowned option in every fixed starter offer.

Distinguish:

- upgrade level / purchased capacity progression;
- current number of carryover slots;
- Powers selected for the coming reset;
- Powers actually active in the current run.

Selection is made from carryover-eligible Powers of the current run. It is not an unrestricted selection from every unlocked PowerDex entry.

```
SelectedPortablePowers.count <= PortableCapacity(purchasedUpgradeProgress)
```

The carried set gives the next run a known foundation. Further choices still build the rest of the combination. Normal Powers remain unique within a run; a carried Power is owned and therefore excluded from normal subsequent offers by the existing ownership rule.

S12 displays capacity 5 with another purchase available. S16 displays five checkboxes selected and 0 Remaining. This establishes a capacity-based selection, not five free starting abilities.

Owner confirmed on 2026-10-09: carried Powers use ordinary ownership rules and simply leave the eligible pool. Ordinary milestone entitlements stay unchanged. Fixed authored options are filtered for ownership as well. The selected specification defines initial capacity, prices and validation timing: a dormant empty credit must not block later actionable credits. Preserve the existing non-blocking pending rule, without granting duplicates or inventing rerolls.

## Choosable Powers

This upgrade changes the number of offered candidates, not the number granted and not portable capacity.

- Existing first-Location baseline: three distinct eligible, unowned candidates; choose one.
- Existing fixed first choice retains its authored options.
- Existing weights, exclusion of owned Powers and durable saved offers remain applicable.
- A purchased increase must not reroll or expand an already generated offer; the existing rule forbids mutating saved offers.
- For later upgrade support, normal offer size is limited by both configured candidate count and the eligible pool size.

The reference screenshot's Value 0 / Max is anomalous and cannot define our baseline or cap. Our selected rule starts at three normal options, adds one per purchase and caps at seven; fixed offers retain their authored candidates minus owned Powers.

## Stage Compression and repeat traversal

Keep the already-approved project formula:

```
RequiredEncounters = max(1, 10 - PermanentEncounterReduction)
```

The reduction ranges from 0 through 9 in the current baseline. It is obtained through permanent reset upgrades. The formula specification selects its unlock, prices, current-Stage snapshot timing and ordinary-profile sampling. Re-entering an unfinished Stage preserves its saved count and credited progress.

- Count encounter clears, not enemies in a simultaneous group.
- Keep normalized World Progress milestones, even when fewer physical fights cross them.
- Never skip a required Location Boss through Stage Compression.
- Owner clarification: fixed encounters are Boss encounters and always have to be fought. Only the count of ordinary progression battles between stages is compressed. Older uses of `encounter` for an ordinary simulated battle do not change this distinction.
- Farming remains possible indefinitely after completion.
- Stage Compression does not speed up the offline clear formula.
- Preserve the existing encounter-reward rules in the economy baseline.

Later start points remain a future extension. Every run starts at Location 1 / Stage 1 and uses upgrades/carryover for acceleration; no later-start purchase or skipped-reward system is activated in the first complete loop.

## Overkill adaptation boundary

S14 defines the reference concept: an attack dealing 10,000 to a 1,000-HP enemy has 9,000 excess damage; a percentage is transferred onward. A separate limit upgrade controls the number of levels traversed.

Owner confirmed on 2026-10-09: transfer to the next living target using normal targeting order, then into the next battle after the last enemy. The [selected specification](../Economy/03_Reset_Formulas_and_Forecast.md) defines post-mitigation excess, packet mitigation, nonrecursive trigger behavior, actual-clear rewards, cross-battle limits and stops at Boss/actionable-choice boundaries. Bosses remain mandatory. Detailed adaptations were finalized under the owner's delegated completion task.

## Gear retention

Approved: gear retention unlocks through progression, is purchased with reset points, and is separate from permanent Collection records. Owner revision 2026-10-28 removes item locking and inventory/storage.

Direct reference evidence: S15 describes a chance to carry equipment through Time Travel and displays 74.58%. Owner clarification now selects this probability-based model for run items. R14 adds the separately purchased permanent capacity and one temporary ad slot from R11 §5; selected instances bypass ordinary rolls.

Selected R14 rule: independently roll unselected equipped items with `p(n)=0.02*n`, n=0…40 (maximum 80%). Selected guaranteed instances survive without a roll. Price of purchase k is ceil(1000×1.5^(k−1)), rounded separately; first/40th/total are 1000 / 7,371,554,881 / 22,114,662,659 Reset Points. Named drops I001–I004 use the same rule. There is no unequipped inventory under the 2026-10-28 revision: new gear is manually accepted into its slot (old instance removed) or sold for EXP based on its source Location (later sale clarification, formula pending). Collection discovery never guarantees item retention.

The owner separately requests a later item system: items obtained from other mechanics with distinct unique buffs. Keep that category separate from run equipment, with its own acquisition and lifetime policy. No slots, sources, upgrade recipe, guaranteed persistence or buff stacking rules are invented here; they are deferred. A Collection discovery record and future special-buff ownership must not be treated as the same state; the current run-equipment model has no Lock.

## Unlock dependencies and scope

Reference Challenges both unlock upgrades and improve reset-currency multipliers. Our Challenges are deferred. The selected access table uses the first four Boss clears and the equipment collection gate. All four Bosses are authored. No included upgrade requires an unimplemented Challenge.

The following are not introduced here: Mastery, Slayer/Hunting, Blood, Universe Reset, Seasons, rerolls/banishes, premium bonuses or paid respec. The visible Reset Upgrades button only proves such an action exists in the reference; its refund rules and inclusion here are unapproved.

## Runtime acceptance checklist

- A reset's reward is understandable and distinct from the owned balance.
- Temporary progress resets; permanent unlocks, upgrades and Collection progress survive.
- Portable capacity changes through its upgrade rather than being fixed at five.
- Only valid selected Powers carry over; ordinary ownership/offer rules still hold.
- The player can buy a useful improvement and feel its benefit on a subsequent run.
- Stage Compression changes traversal without bypassing mandatory boss rules or altering offline speed.
- Retention and unique-item Collection records remain independent.
- None of the included upgrades depends on an unimplemented Challenge to become accessible.

## Decision coverage and remaining validation

| ID | Selected rule/data | Remaining validation |
|---|---|---|
| R01 | Payout/depth formula supplied; validate first-reset accessibility | Weak builds must have a practical path to reset |
| R02 | Prices/effects/caps/timing supplied for all included families | Validate purchase tradeoffs and economy pace in the actual game |
| R03 | Replacement unlock table and four-Location content authored | Implement and test the complete access chain |
| R04 | Ordinary ownership exclusion confirmed; empty-credit integration specified | Test carried fixed starters and later queued choices |
| R05 | Equipped-only independent rolls and curve selected | Test value of retained gear and item-loss UX |
| R06 | Routing, packet/reward/limit rules selected | Test real side effects and Boss/choice boundaries |
| R07 | Start at first Stage selected | Later-start system deferred rather than left partially active |
| R08 | Bounded Amplifier exponent and downed formula selected | Test death-trigger builds and numerical clock behavior |

Screen contents and navigation will be specified in the next UI iteration, after the corresponding rules are understood.
