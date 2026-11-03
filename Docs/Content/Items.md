# Items

**November 2026 update:** [World and item package](../IterationNov/WorldItems.md) supersedes the four-location drop bands and fixed-only named-affix rules below. This file remains the historical v1 design record.

**Status:** selected v1 named run-item content; initial balance

**Date:** 2026-10-09

## Purpose

Define authored named items that act as explicit buildcraft and farming targets.

Procedural ordinary equipment is governed by the Gear document.

# Location 01 — Goblin Outskirts / Goblin Camp

## I001 — Hobgoblin Bulwark

**Type:** Named equipment  
**Slot:** Accessory  
**Source:** Stage 8 — Hobgoblin Guard  
**Drop chance:** 5% per completed Hobgoblin Guard encounter  
**Drop roll:** Independent from the Stage 8 procedural gear roll  
**Item Level:** Source reference-equivalent level

### Unique effect

```
BonusMaxDamage = 50% of current Block
```

Equivalent:

```
MaxDamage += Block × 0.50
```

The effect updates dynamically when Block changes.

### Design role

Hobgoblin Bulwark is the first explicit targeted gear farm.

It teaches that an item can:

- connect two combat stats;
- turn defense into offense;
- create a reason to stop Auto Push and farm a known Stage;
- become more valuable depending on Powers and stat allocation.

Primary synergy directions:

- Strength;
- Vitality;
- Block;
- Iron Constitution;
- Stone Form;
- future Block-scaling effects.

It is intentionally **not required** to defeat the Goblin Chieftain.

### Farming expectation

At a 5% independent drop chance:

```
Expected encounters per drop = 1 / 0.05 = 20
```

Chance to see at least one copy during the mandatory 10 Stage-8 encounters:

```
1 - 0.95^10 ≈ 40.13%
```

This means many players will discover the concept naturally, while players who specifically want it can deliberately farm Stage 8.

### Procedural affixes on named items

Hobgoblin Bulwark does **not** roll ordinary procedural affixes in the first implementation.

It is a predictable targeted named drop whose identity is its unique Block → Max Damage conversion.

Future named items may explicitly opt into hybrid fixed + procedural affixes if authored that way.

# Locations 02–04 — additional named run items

These are project-authored additions under the delegated small-world task. The [Location specification](Locations_02_04.md) defines their source profiles. All three have an independent 5% roll per completed Stage-8 Elite battle, alongside that battle's procedural roll. ItemLevel is `floor(source depth)`, without RNG. No procedural affixes are rolled. ItemLevel is descriptive for these fixed scaling effects; it does not multiply them.

| ID / name | Slot | Source | Fixed effects |
|---|---|---|---|
| I002 — Quarry Sigil / Печать карьера | Accessory | Location 2 Stage 8, Quarry Enforcer | MaxDamage += 2 × fully resolved DEX |
| I003 — Scout Charm / Талисман разведчика | Accessory | Location 3 Stage 8, Veteran Raider | Accuracy ×2; Evasion ×2 |
| I004 — Warden Heart / Сердце хранителя | Chest | Location 4 Stage 8, Inner Guard | MaxHealth ×1.5; Regeneration ×2 |

I002's conversion updates dynamically and adds before receiving MaxDamage multipliers, like I001's Block conversion. It gives a Dexterity build an alternative to I001; both occupy the same slot. I003 supports reliable hits, avoidance and Accuracy-to-MinDamage synergies. I004 trades the Chest slot's procedural affixes for scaling survival. I003/I004 use the existing derived-stat multiplier layer; changing MaxHealth preserves current HP percentage and never grants a free heal. Unequipping removes the corresponding contribution immediately.

First discoveries unlock C006/C007/C008 respectively; see [Collections](Collections.md). Physical copies are ordinary run gear: only equipped instances receive the selected reset-retention roll, and a Collection record does not protect them. Duplicates can drop and count as new finds, but discovery rewards grant once. These are not items from the deferred special-buff system.

No named drop is a required key for a Boss or upgrade. At 5%, expected clears per copy are 20; compression means fewer mandatory attempts, not a compensating drop-rate increase. Players can deliberately farm the eligible Stage if they want a specific item.
