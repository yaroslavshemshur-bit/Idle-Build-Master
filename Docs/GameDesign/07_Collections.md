# 07 — Collections

**Status:** selected v1 starter rules and content; gameplay tuning pending.

**Date:** 2026-10-09

## Role in the first complete loop

Collections are parallel permanent progression. They make targeted farming productive even when a run cannot push farther. Resetting does not erase their progress or earned permanent rewards.

Reference roles:

- Hypixel SkyBlock informs resource / collection progression and the longer-term direction already approved by the owner.
- Idle Superpowers achievements inform the tier and reward pattern, per owner clarification on 2026-10-08.
- These references do not authorize crafting, Slayer, Hunting shards or a separate full achievement system in the current iteration.

This document consolidates the supported system structure. It does not pretend that the source screenshots specify our resource drop tables or final rewards.

Owner delegated the initial Collection set on 2026-10-08 and completion of the small world on 2026-10-09. [Starter Collections](../Content/Collections.md) now defines C001–C008, thresholds, duplicate handling, reward math, manual claims and completion behavior. Those definitions govern the starter set; unresolved generic questions below apply to later tracks. The starter set uses farming-source counters without adding a resource economy. Gameplay bot validation waits for a meaningful playable build.

## Two collection categories

### Resources / farming targets

Progress is associated with specific resources or farming sources rather than only generic World Progress. The exact resource list and qualification rules remain to be authored.

Do not treat enemy kills, encounter clears, resource drops and resource quantities as interchangeable counters. Each Collection must state which event advances it and by how much.

### Unique items

Unique items also have permanent Collection records.

Keep these concepts separate:

1. A unique item was obtained and its Collection progressed.
2. An item instance currently exists in the inventory or equipped slots.
3. That instance is eligible to survive a reset.

Losing an instance at reset does not erase its permanent Collection record. A Collection record does not recreate the instance or grant reset protection.

For starter C005, first acquisition of I001 counts once per item definition. Repeat copies remain usable run gear and count toward the separate gear-find track C004, but grant no repeat C005 reward. Other future unique tracks must state their own repeat rule. No duplicate-item currency is introduced.

## Tier and reward structure

Supported pattern:

**Qualifying acquisition/progress → threshold reached → tier earned → explicit manual claim → permanent reward and/or unlock.**

Each authored Collection requires:

| Field | Purpose |
|---|---|
| Identity and theme | What is being collected and why the player recognizes it |
| Eligible sources | Where the player can intentionally farm it |
| Count rule | Acquisition / discovery / quantity rule, including repeat unique items |
| Ordered thresholds | Requirements for successive tiers |
| Reward for each tier | Concrete permanent benefit or unlock |
| Completion / later-tier behavior | What happens after the last authored tier |
| Offline eligibility | Whether normal offline rewards can advance this track |
| Claim behavior | Explicit manual claim, separate persistent earned/claimed states |

An earned tier/reward is not repeatedly awarded when the same run resets. Permanent unlocks expand future opportunities; they do not necessarily grant an active run Power or item immediately.

## Reward reference and limits

The [screenshot audit](../References/IdleSuperpowers_Screenshots_2026-10-08.md), S03–S05, shows achievement rewards combining:

- permanent multipliers;
- selected-tier Power unlocks;
- currency rewards in the original game.

For our Collections, adopt that layered reward pattern as the design direction. Initial assignments are in [Starter Collections](../Content/Collections.md); they combine numeric bonuses and a reset-upgrade unlock. Currency rewards in the screenshots do not by themselves approve Gems, Gold or a new currency for our first loop.

Existing design intent favors useful new build options alongside numerical growth. A short initial Collection can demonstrate this with a small authored set of tiers; no 1,000-tier table is required just because the reference supports one.

**Observed examples, not our reward table:**

- Ouch tier 1: 1,000 total incoming damage; EXP multiplier x1.01, Poison Tears unlock, one Gem.
- Ouch next tier 74: 1e76 total incoming damage; EXP multiplier x2.09, one Gem.
- Flash tier 30: reach level 501 within 44.18 seconds; Time Energy multiplier x3.24, Berserk unlock, one Gem.

The displayed late-tier multipliers suggest exponential reward growth, but their complete stacking rule has not been verified. Do not assign all Collections `1.01^tier` or compound a cumulative display again without defining what the value means.

## Interaction with existing systems

### Powers

A Collection reward can permanently unlock a Power when the authored reward says so. Under the existing Power rules:

- unlocking makes it eligible for future appropriate offers;
- it does not change an offer already generated and saved;
- it does not bypass the one-copy-per-run rule;
- receiving the Power in the current run still requires the appropriate grant/choice rule.

### Gear

Named items retain their existing drop sources. Collection credit does not increase a drop chance or protect a gear instance unless a separately approved reward explicitly says so.

### Reset

Collections and their earned rewards persist independently of reset-currency purchases. A player can progress a Collection in an otherwise weak run. Collections do not impose a forced end to the run.

### Offline farming

Follow [Offline Farming](../Economy/01_Offline_Farming.md): eligible routine rewards use normal Stage reward definitions. When a Collection's counting rules include those rewards, offline gains can advance it.

An unlock earned during an absence must not increase rewards for later virtual clears within that same already-calculated absence. EXP remains unspent, gear unequipped and strategic choices unmade until the player acts.

### Stage Compression and Overkill

Use the Collection's declared count basis, not a generic conversion from progress units to rewards. Fewer required encounters do not automatically grant credit for omitted encounters. Overkill-related Collection credit remains part of the unresolved Overkill reward adaptation.

## Information needed from the future interface

The player needs to understand the source, current progress, next threshold and next reward, and distinguish a permanent record from a currently owned item. These are information requirements, not a screen layout.

The reference achievement overview/detail pattern provides source evidence for the next UI iteration. Screen grouping, elements and claim actions will be designed separately.

## Starter decision coverage and later extensions

| ID | Open item | Required result |
|---|---|---|
| C01 | Authored for eight starter tracks | Later resources/sources need their own definitions |
| C02 | I001–I004 are discovery-once; repeats count only in general gear finds | Later unique tracks may differ explicitly |
| C03 | Eight tracks have thresholds and concrete rewards | Bot testing will tune their pace/value |
| C04 | Tier factors multiply once; timing is specified in content | Do not reapply an accumulated multiplier |
| C05 | Manual Claim / Claim All selected on 2026-10-29 | Bonuses apply only after claim; progress and pending claims survive reset |
| C06 | Keep counters, stop at last authored reward | Future tiers require authored reward definitions |

The starter content now exercises farm tracks, a unique-item record, permanent numeric rewards and an upgrade-family unlock. This is a small content set; it does not require the deferred full achievement system.

## Runtime acceptance checklist

- A selected farm source advances the intended track by the specified amount.
- The same qualifying reward cannot accidentally count twice.
- A reached tier remains unclaimed until manual Claim / Claim All; the claimed reward applies once. Both states persist through reset.
- A Power unlock respects existing offer/ownership rules.
- Collection ownership is independent of physical item ownership and retention.
- Online and eligible offline rewards follow the same counting definition.
- Newly earned offline bonuses do not retroactively improve that absence.
- A completed small content set does not require inventing missing tiers or rewards.
