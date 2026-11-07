# 05 — Gear

**Status:** v0.7 — pending queue and temporary ItemLevel sale curve
**Date:** 2026-10-28

## Owner clarification — 2026-10-29 (supersedes pending decisions below)

Temporary sale EXP equals the item's **Item Level**, independent of rarity or income multipliers. Keep this calculation in one replaceable rule; retain the item's source Location for the later final pricing design. Never infer origin from the player's current Location.

Online and offline drops enter a durable unresolved queue, newest first. Accepting equips into the matching slot and destroys the displaced instance without paying for it; selling pays once for the new candidate and leaves equipped gear unchanged. Each decision removes that candidate atomically and advances to the newest remaining one, or to equipped gear when empty. Browsing gear does not resolve anything. A newly arriving candidate must not turn an old pointer gesture into a decision about another item.

Combat continues through all UI, including the required Power choice. Save/relaunch preserves the queue and current view, with existing combat snapshot restoration; restarting the current fight is not approved. A voluntary run reset deletes pending drops with that run. Queue acquisition credits Collections once; inspection/equip/sale/load are not new acquisitions.

No backward compatibility work is required during this pre-release iteration. The owner explicitly selected clearing old test progress and creating a fresh save. Save schema 3 uses a one-time development epoch reset; subsequent starts retain the new save. The following dated migration/pricing questions are historical, not blockers for this implementation.

## Owner revision — 2026-10-28

The player has six equipped slots and **no inventory or item storage**. A newly received item offers only two outcomes: replace the item in its matching slot, or **sell the new item for EXP**. This later owner clarification replaces the earlier discard-without-reward rule. Replacing removes the old instance; it does not move to a bag. An empty slot uses the same acceptance action to equip the new item. There is no unequip-to-storage action, deferred stash, Auto Equip, item lock, inventory filter or inventory sorting in this version.

### Sale price and source Location — later owner clarification, 2026-10-28

- The sale price is calculated relative to the **Location where that item was found**, not the player's current Location when selling it.
- The item/reward provenance must retain a stable source Location ID for this calculation. Retaining/equipping an instance does not change its original source.
- The replacement screen shows `Sell for {price} EXP`; selling removes the new candidate and grants that EXP once, leaving current equipment unchanged.
- Accepting the new item continues to remove the previous equipped instance. The sale reward here belongs to the explicit sale of the new candidate.
- **Unresolved:** exact formula, per-Location base values, rounding, other pricing factors and treatment of legacy items with unknown source. The mockup's `400 EXP` is illustrative, not approved balance. Do not substitute the current Location for missing provenance or invent a price.
- This is a documentation revision; sale commands, provenance/save migration and replacement-screen runtime are not implemented by it.

Ordinary items have **at most three stat affixes**, with counts **1 / 1 / 2 / 2 / 3 / 3** for Common / Uncommon / Rare / Epic / Legendary / Godlike. A special effect is separate from that limit; this does not grant a new special effect to any item that lacks one in its definition. Named items retain their authored rules, including no ordinary procedural affixes unless explicitly opted in.

These rules supersede the earlier unlimited inventory, Lock, conservative Auto Equip and 1–6 affix requirements. They are documentation decisions; the existing runtime inventory/commands have not been migrated in this task. The current delivery prepares the Equipment panel and its art brief. The replacement screen is a separate next task. Its pause policy, handling of simultaneous/offline drops and compatibility with existing saves must be specified before implementing that flow; none may be implemented as a hidden player inventory or silent strategic choice.

## Purpose

Gear is a run-level build component and a major reason to farm specific content.

It should:

- create exciting drops;
- support Power synergies;
- create reasons to revisit Stages and Locations;
- offer both broad stat progression and specific build-defining chase items;
- remain useful without replacing Powers as the primary build system.

The game uses a **hybrid gear model**:

1. procedural ordinary gear;
2. rarer named build-defining items.

### Two item systems — owner clarification, 2026-10-08

The hybrid model above is entirely **run equipment**. Its items, including named I001, are subject to chance-based reset retention.

A separate later system will contain items earned through other mechanics that give distinct unique buffs. Reserve a separate item category and ownership/effect lifecycle for it; do not infer that every named run drop belongs to that system. Its acquisition, activation, slots, persistence and stacking will be specified later. No content or implementation for that later system is required now. A permanent Collection record is separate from both physical-item systems.

## Gear acquisition

Primary source:

**Enemy and Boss drops.**

A shop may exist later as a supporting system, but normal progression should not depend on repeatedly checking a shop for the main equipment upgrades.

Drop-based gear is important because it gives each Stage / Location direct farming value.

Future sources can include:

- Boss drops;
- elite enemies;
- quests;
- Collections;
- challenges;
- shops;
- crafting / upgrading systems if later needed.

## Six equipment slots

All six equipment slots exist from the beginning.

Gear drops begin only after an early progression milestone, normalized to approximately the reference game's level-10 gear introduction in the first Location.

Working slot structure:

1. Weapon
2. Head
3. Chest
4. Gloves
5. Boots
6. Accessory

The exact fantasy labels can change, but the six-slot structure should remain data-driven.

The player should not need to unlock basic equipment slots one by one.

Progression should come from the items themselves and later from retention across resets.

## Procedural ordinary gear

Most normal drops are procedurally generated.

Display ordinary drops by their localized slot name. Unique drops have one- or two-word localized names tied to their fixed effect. Use the same name wherever the item appears, including its collection entry.

In the first run, each of stages 1-1 through 1-5 awards at least two items across its progression clears. Roll normal gear on the last required fight, then award any missing items using that fight's gear profile. Count awarded items even if sold. Offline rewards and repeat farming are separate. Save the count while a stage is in progress and settle the top-up with its clear.

A normal item is described by:

- equipment slot;
- item level / source difficulty;
- rarity;
- affixes;
- numerical affix values.

This creates continuous loot variation without requiring every drop to be authored manually.

## Item Level

For the first Location:

```
ItemLevel = reference-equivalent level of the source
```

There is no additional Item Level RNG in the first implementation.

Examples:

- gear unlock area → around Item Level 10;
- mid-Location drops → around Item Level 30–40;
- Stage 8 → around Item Level 50–56;
- Stage 10 / Boss → up to Item Level 70.

Later permanent progression may increase effective item level or source quality, but the first Location uses the source level directly.

## Affix magnitude

First calibration baseline:

```
AffixPower = max(1, round(ItemLevel / 5))
```

Primary affixes:

```
STR = +AffixPower
VIT = +AffixPower
AGI = +AffixPower
DEX = +AffixPower
```

Derived affixes use:

| Affix | Formula |
|---|---:|
| Min Damage | +0.75 × AffixPower |
| Max Damage | +3.0 × AffixPower |
| Max Health | +150 × AffixPower |
| Regen/sec | +0.15 × AffixPower |
| Accuracy | +1.5 × AffixPower |
| Evasion | +1.5 × AffixPower |
| Block | +0.75 × AffixPower |
| Attack Speed Rating | +0.015 × AffixPower |

These derived values are intentionally stronger in their narrow domain than the equivalent primary-stat contribution because primary stats improve multiple combat outcomes simultaneously.

Example at Item Level 70:

```
AffixPower = 14
STR / VIT / AGI / DEX = +14
Min Damage = +10.5
Max Damage = +42
Max Health = +2100
Regen/sec = +2.1
Accuracy = +21
Evasion = +21
Block = +10.5
Attack Speed Rating = +0.21
```

## Named build-defining gear

Some rare items are authored items with fixed or partially fixed mechanics.

Examples:

- Crits apply Bleed.
- Reflect damage can Crit.
- On Evade, gain temporary Attack Speed.
- Poison spreads when an enemy dies.
- Retain part of a combat stack after death.

These items are intended to become **farm targets**.

The player should be able to think:

> “I want that item, so I know what Boss / Stage / Location I should farm.”

Named items are one of the main bridges between world content and buildcraft.

### Named-item affix rule

First implementation:

- named items use their authored fixed identity/effect;
- named items do **not** roll the ordinary procedural affix set by default;
- a future named item may explicitly opt into procedural affixes through its own definition.

This keeps a targeted named drop predictable and avoids turning its identity into another rarity-roll problem.

## Rarity

First implementation uses a readable rarity ladder close to the reference direction:

1. Common
2. Uncommon
3. Rare
4. Epic
5. Legendary
6. Godlike

For the first implementation, rarity determines **affix count**:

| Rarity | Affix count |
|---|---:|
| Common | 1 |
| Uncommon | 1 |
| Rare | 2 |
| Epic | 2 |
| Legendary | 3 |
| Godlike | 3 |

The limit is three ordinary stat affixes. An authored special effect is displayed separately and does not consume one of those lines. Rarity does not itself promise a special effect.

Rarity does **not** multiply the numerical strength of an affix.

Affix magnitude is determined primarily by Item Level.

The first affix on every ordinary procedural item is always one of the four primary attributes:

- Strength;
- Vitality;
- Agility;
- Dexterity.

Additional affixes can roll from the full first-implementation pool:

- Strength;
- Vitality;
- Agility;
- Dexterity;
- Min Damage;
- Max Damage;
- Max Health;
- Regeneration;
- Accuracy;
- Evasion;
- Block;
- Attack Speed Rating.

Rarity should **not** mean that a higher-rarity item is automatically correct for every build.

A lower-rarity item with the right affixes can be better for a specific build.

## No universal Gear Score

Do not reduce item evaluation to one authoritative Gear Score.

That would conflict with buildcraft.

For example:

- an item with more Strength may be better for a Max Damage build;
- an item with less raw damage but more Agility can be better for a proc build;
- defensive stats can be more valuable when preserving combat stacks matters.

The UI can show stat differences, but should not claim one item is universally better when meaningful trade-offs exist.

## Manual equipment

The player decides whether to equip each newly received item in its matching slot or sell that new item for EXP. A replacement destroys the previous equipped instance; it cannot be stored or recovered from an inventory. Selling the new item leaves the currently equipped item unchanged and pays the approved source-Location-based price. A newly accepted item fills an empty matching slot without displacing another item.

The item comparison UI should show:

- stats gained;
- stats lost;
- special mechanics gained/lost;
- relevant derived-stat changes where practical.

Manual choice is the authoritative behavior.

## Manual choice only

Auto Equip and Lock are removed from the current scope. Even a numerically stronger drop is resolved through the player's replace/sell choice. Inspection of equipped gear does not offer a way to move it to storage. Reset retention is governed separately below.

## Gear and buildcraft

Gear should primarily do three things.

### 1. Reinforce an existing build

Examples:

- more Strength;
- more Agility;
- more Accuracy;
- more Block.

### 2. Redirect a build

A strong drop can create a reason to adapt future Power choices.

Example:

A player planned Strength / Block but finds an item with a powerful Evasion interaction.

The run can pivot.

### 3. Unlock a mechanical interaction

Named items can create rule-breaking effects normally unavailable from basic stats.

This is the most valuable long-term gear design space.

## No inventory or storage

Only the six equipped slots are player item storage. A new drop is a candidate for an immediate replace/sell decision, not a stored spare. The Equipment panel displays these six slots; it has no bag, item count/capacity, filters, sorting or salvage controls. Manual sale for EXP belongs to the new-item replacement screen, not a separate inventory or shop.

Multiple-drop and offline candidate delivery rules remain to be specified with the replacement flow. A transient/durable pending decision must not become an inventory where the player saves items for later builds.

## Gear and reset

Early progression:

**most gear resets with the run.**

Owner clarification, 2026-10-08: run equipment carries over **with a chance**, following the reference. The earlier protected-slot proposal is superseded. Permanent reset upgrades improve retention; the six equipment slots do not define a guaranteed retention capacity.

The supplied screenshot displays 74.58% on that account. The [selected v1 formula specification](../Economy/03_Reset_Formulas_and_Forecast.md) supplies `p(n)=1-0.9^n`, exact 100% at level 94, and independent rolls for the six equipped items only. There is no unequipped inventory under the 2026-10-28 revision. These eligibility/curve rules were selected under the owner's delegated completion task on 2026-10-09. Named I001–I004 follow the same rule, and survivors are not new Collection acquisitions.

Owner decisions, 2026-10-04:

- Gear retention is unlocked through progression and purchased using reset points.
- Unique items also contribute to a permanent Collection.
- Permanent Collection progress and retention of an actual item instance are separate. A unique-item Collection does not itself grant automatic item retention.
- Starter Collection rewards and duplicate handling are now authored in [Starter Collections](../Content/Collections.md); retention progression and eligibility are separately specified in the formula proposal.

See [Collections](07_Collections.md) for the permanent record, tier/reward structure and remaining unique-item decisions.

Important design constraint:

A rare drop should be exciting, but the cost of losing it on reset must not make the player feel permanently unable to reset.

The retention curve should solve that tension over time.

## Drop targeting

The system should support known drop sources.

A Location / Stage / Boss can have:

- general drop pool;
- slot biases;
- rarity modifiers;
- named-item table;
- unique Boss drops.

This allows purposeful farming.

The UI should eventually communicate where discovered items can drop.

## First Location requirements

The first Location should already demonstrate the gear loop.

Baseline timing:

- the first ~14% of the Location teaches combat and the first Power without loot noise;
- gear drops begin around the normalized reference level-10 milestone;
- from that point onward, all six slots can drop.

### Procedural drop chances

After gear is unlocked:

```
Normal encounter procedural gear chance = 20%
Stage 8 Elite procedural gear chance = 35%
Boss procedural gear drop = guaranteed
```

Normal / Elite procedural rarity table:

| Rarity | Chance |
|---|---:|
| Common | 60% |
| Uncommon | 25% |
| Rare | 10% |
| Epic | 4% |
| Legendary | 0.9% |
| Godlike | 0.1% |

Boss guaranteed procedural rarity table:

| Rarity | Chance |
|---|---:|
| Rare | 60% |
| Epic | 30% |
| Legendary | 9% |
| Godlike | 1% |

The Boss therefore never drops Common or Uncommon gear from its guaranteed procedural reward.

This gives the first Boss a visibly better loot profile without making Legendary/Godlike routine.

### First named farm item

Stage 8 Hobgoblin Guard has an independent named-item roll:

```
Hobgoblin Bulwark drop chance = 5%
```

This roll is separate from the Stage 8 procedural 35% gear roll.

The item is defined in `Docs/Content/Items.md`.

The first Location includes:

- drops across all six slots;
- procedural affixes;
- item comparison;
- manual equip;
- manual replace/sell-for-EXP choice without inventory;
- one explicit targeted named-item farm source.

All six slots have equal weight under D19. [Locations 2–4](../Content/Locations_02_04.md) specify the complete first-version continuation loot tables and named drops; later content beyond that set is deferred.

## Locked decisions from v0.3

1. Gear primarily drops from combat rather than being shop-first.
2. All six equipment slots are available immediately.
3. Gear uses a hybrid model: procedural ordinary gear + named build-defining items.
4. Rarity does not override build-specific item value.
5. There is no authoritative universal Gear Score.
6. Manual equipment is always available.
7. Auto Equip is excluded; accepting or selling a new item is a manual choice (2026-10-28).
8. All replacement trade-offs are reviewed by the player.
9. Lock is excluded together with automatic item handling (2026-10-28).
10. Most gear initially resets with the run.
11. Permanent progression later increases gear retention.
12. Specific content can have targetable item drop tables.
13. Common through Godlike use 1 / 1 / 2 / 2 / 3 / 3 ordinary stat affixes; special effects are separate (2026-10-28).
14. The first affix on an ordinary item is always a primary stat; later affixes use the 12-stat first-implementation pool.
15. Rarity does not increase affix magnitude; Item Level controls affix magnitude.
16. First-Location Item Level equals source reference-equivalent level.
17. First-Location AffixPower is max(1, round(ItemLevel / 5)).
18. Normal encounter procedural gear chance is 20% after gear unlock.
19. Stage 8 Elite procedural gear chance is 35%.
20. Normal/Elite rarity chances are 60/25/10/4/0.9/0.1% from Common through Godlike.
21. First Boss guarantees one procedural item with Rare/Epic/Legendary/Godlike chances of 60/30/9/1%.
22. Stage 8 Hobgoblin Guard has a separate 5% named-item roll for Hobgoblin Bulwark.
23. No inventory or storage: keep only the six equipped items; accept a drop into its matching slot or sell it for EXP (2026-10-28, later sale clarification).
24. Named items do not roll ordinary procedural affixes unless the item definition explicitly opts in.
25. Replacing an equipped item removes the old instance rather than storing it (2026-10-28).
26. Selling the new item leaves the equipped item unchanged and grants EXP based on its source Location; an empty slot may receive the new item through acceptance (2026-10-28, later sale clarification).
27. Location Boss guaranteed gear is a first-clear-per-run reward under Run Progression rules.

## Later / not required for the first playable Location

The following do not block current implementation:

1. Salvage / auto-disposal beyond the approved manual sale of a new candidate. Manual-sale pricing requires the separate formula decision above.
2. Exact retained-gear progression.
3. Exact slot weighting / slot biases.
4. Later-location rarity and Item Level progression.
5. Multiple-drop/offline delivery and pending-choice/save compatibility rules for the separate replacement-screen task; no inventory is authorized.
6. Named items that explicitly opt into hybrid fixed + procedural affixes.
