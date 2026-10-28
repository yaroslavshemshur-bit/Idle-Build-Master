# Locations 02–04 — first complete progression chain

**Status:** selected v1 authored content, 2026-10-09. Prepared under the owner's delegation to finish rules and the small complete world. This is implementation-ready design data, not a claim that the Unity content or combat balance has been tested.

## Scope and navigation

Read [World and first version](../GameDesign/06_World_and_First_Version.md) for reset behavior, access gates and the content boundary. [Location 1](Location_01_Mechanical_Baseline.md) remains the early-game baseline. Each following Location has ten ordinary Stages, ten source profiles per Stage, and one mandatory Boss. A previous Boss must be defeated in the current run; permanent discovery does not bypass that gate.

| Location | Working title | Build pressure | Boss's permanent unlock |
|---|---|---|---|
| 2 | Iron Quarry / Железный карьер | Block, minimum damage, sustained single-target damage | Stage Compression |
| 3 | Raider Pass / Перевал налётчиков | Accuracy, attack frequency, survival against groups | Overkill |
| 4 | Ash Citadel / Пепельная цитадель | Mixed defense/offense and sustained Boss damage | Four Stat Amplifiers |

These are composition changes and parameter variants of existing mechanics. They require no new attack type, manual dodge, status family or unique animation system. Ordinary/armored goblin bodies can be reused with quarry equipment, light raider equipment and dark citadel armor respectively. The three Bosses reuse the large body and shield cycle, with distinct silhouette attachments and palette.

## Complete ordinary-enemy data

For Location `loc=2..4`, Stage `s=1..10`, source slot `j=1..10`:

```
P = 10*(s-1)+j
L = 70*(loc-1)+1+69*P/100
BasePrimary(L) = 4.306533075*(10^((L-1)/50)-1)
EnemyStat = BasePrimary(L)*RoleCoefficient/sqrt(N)
BattleBaseEXP = L^2
ItemLevel = floor(L)
```

Keep floating-point stat/EXP values; rounding in UI does not alter simulation. `N` is the initial number of enemies. Role coefficients are in STR/VIT/AGI/DEX order:

| Code | Role | STR | VIT | AGI | DEX |
|---|---|---:|---:|---:|---:|
| B | Basic | 1 | 1 | 1 | 1 |
| F | Fast | 0.55 | 0.65 | 1.8 | 1 |
| A | Armored | 1.25 | 1.75 | 0.35 | 0.65 |
| S | Swarm | 0.65 | 0.65 | 1.55 | 1.15 |
| E | Elite Armored | 1.6875 | 2.3625 | 0.4725 | 0.8775 |

E is A with the existing 1.35 multiplier. It has no Boss phases. All derived stats and action timing use the existing Combat formulas, with no additional Location-specific multipliers or enemy Powers. Every enemy receives `BattleBaseEXP/N` before applicable reward modifiers; a group never grants N complete battle budgets.

Composition strings below specify near-to-far order: `ABF` means Armored, Basic, Fast at authored formation distances 1,2,3. Within a role, assign actor indices in that order. This gives the existing nearest-living-target rule a deterministic result, including Overkill. Distances are targeting order, not movement mechanics.

| Stage | Location 2 composition | End L | Location 3 composition | End L | Location 4 composition | End L |
|---:|---|---:|---|---:|---|---:|
| 1 | AB | 77.9 | FF | 147.9 | AAB | 217.9 |
| 2 | A | 84.8 | FB | 154.8 | FFSS | 224.8 |
| 3 | ABF | 91.7 | SSSS | 161.7 | AFF | 231.7 |
| 4 | AA | 98.6 | AFF | 168.6 | SSSSSS | 238.6 |
| 5 | FBB | 105.5 | FFF | 175.5 | AA | 245.5 |
| 6 | ABB | 112.4 | SSSSSS | 182.4 | ABFF | 252.4 |
| 7 | ASS | 119.3 | ABF | 189.3 | ASSS | 259.3 |
| 8 | E | 126.2 | E | 196.2 | E | 266.2 |
| 9 | AFF | 133.1 | FFSS | 203.1 | AAFF | 273.1 |
| 10 | AAB | 140 | AFF | 210 | ABFSS | 280 |

Local role names:

| Role | Iron Quarry | Raider Pass | Ash Citadel |
|---|---|---|---|
| B | Quarry Worker / Рудокоп | Raider / Налётчик | Citadel Soldier / Солдат цитадели |
| F | Tunnel Runner / Бегун тоннелей | Pass Scout / Разведчик перевала | Ashblade / Пепельный клинок |
| A | Quarry Guard / Страж карьера | Shield Raider / Щитоносец | Citadel Guard / Страж цитадели |
| S | Tunnel Runt / Тоннельный коротыш | Raider Runt / Мелкий налётчик | Ash Runt / Пепельный коротыш |
| E | Quarry Enforcer / Надзиратель | Veteran Raider / Ветеран налётчиков | Inner Guard / Внутренний страж |

The [generated ledger](World_01_04_Ledger.json) expands all 400 ordinary source profiles across Locations 1–4 into exact primary stats, EXP, ItemLevel, formation order and milestones. Its IDs are design keys; runtime asset IDs must be mapped explicitly without breaking existing saves. Regenerate with `node Docs/Content/Tools/world_baseline.mjs` from the repository root. The Markdown formulas/tables are authoritative; the ledger is their reproducible expansion.

### Compression and repeat farming

For the Stage's saved required count R, use source slots `ceil(10*i/R)`, i=1..R. Only actually fought profiles grant EXP, loot and Collection credit. Milestone crossings use the resulting normalized progress, so compression does not lose Power entitlements. The final source slot is always 10.

After completion, online and offline farming use source slot 10, the Stage's final reward profile, on every repeat clear under the [economy baseline](../Economy/00_Reference_Economy_Baseline.md). Only accessible completed ordinary Stages qualify for [Offline Farming](../Economy/01_Offline_Farming.md). Farm clears do not advance beyond an uncleared Boss or manufacture another milestone reward. Offline mode cannot defeat these Bosses. Do not substitute virtual kill events for actual combat achievements.

## Boss parameters and rewards

All Bosses enter Normal, then Fortify until their successful-hit counter breaks, then Exposed, then Normal again. The counter resets on each Fortify entry. A connected direct hero attack, including a counterattack resolved as a direct attack, removes one segment; misses, reflection, self-hits and death bursts remove none. The breaking hit uses the pre-break Block; the next action sees Exposed. Block factors replace one another by phase, rather than accumulating. No extra Exposed damage multiplier is applied.

| Parameter | Boss 2: Quarry Overseer / Смотритель карьера | Boss 3: Raider Captain / Главарь налётчиков | Boss 4: Citadel Warden / Хранитель цитадели |
|---|---:|---:|---:|
| Depth D | 140 | 210 | 280 |
| STR / VIT / AGI / DEX relative to BasePrimary(D) | 1.1 / 2.4 / 0.8 / 1.1 | 1.3 / 1.8 / 1.4 / 1.3 | 1.35 / 2.5 / 0.85 / 1.25 |
| Approximate primary stats, display only | 2,850 / 6,218 / 2,073 / 2,850 | 84,731 / 117,320 / 91,249 / 84,731 | 2,210,347 / 4,093,235 / 1,391,700 / 2,046,617 |
| Normal duration | 6 s | 8 s | 6 s |
| Fortify Block factor | ×3 | ×2 | ×4 |
| Hits to break | 12 | 10 | 20 |
| Exposed duration | 6 s | 5 s | 8 s |
| Exposed Block factor | ×0.25 | ×0.5 | ×0.2 |
| Stun-duration coefficient | 0.2 | 0.2 | 0.2 |
| Base EXP | 19,600 | 44,100 | 78,400 |
| Guaranteed procedural item ItemLevel | 140 | 210 | 280 |

Use formula results, not the rounded display row, for primary stats. No additional Boss passives are implied. The hero being downed pauses enemies, Boss phase clocks, enemy effects and regeneration under the existing combat rules. A death does not heal/restart the Boss. Leaving an unfinished Boss abandons it; returning creates a fresh Boss. No hard-fail timer is introduced.

Each Boss grants EXP and its guaranteed item once per run. Its permanent account unlock grants once ever. It does not directly grant reset currency: the player receives the depth-based payout when resetting. Boss 2 opens Location 3, Boss 3 opens Location 4; Boss 4 ends the authored push route. Bosses 2–4 do not advance the explicitly Goblin-Chieftain-only C003 counter.

## Milestones and Power access

| Location / normalized progress | Event |
|---|---|
| 2 / 14 | D80: P011 Dragon Breath becomes eligible |
| 2 / 28 | D90: P012 Domination becomes eligible |
| 2 / 43 | D100: P013 Pain-Forged Strength becomes eligible |
| 2 / 44 | D101 normal Power choice |
| 3 / 15 | D151 normal Power choice |
| 3 / 87 | D201 normal Power choice |
| 4 / 58 | D251 normal Power choice |

Every reached ten-depth threshold also grants its once-ever Progress EXP factor specified in the World document. At D70/140/210/280 the accumulated Progress factor is approximately 1.3142 / 2.7255 / 8.6731 / 41.3196. These bonuses are account progress; resetting does not grant them again. Terminal depth milestones can be reached at ordinary Stage 10; they do not imply that the Boss has been defeated.

The stat/Damage Taken unlocks for P014–P025 remain independent of Location gates. Their complete effects are in [Powers](Powers.md). A Power becoming eligible does not grant ownership or replace a saved offer. All 25 definitions belong to the complete version; no guarantee is made that every threshold is reached on the first passage through this content.

## Loot and named farming targets

Later ordinary Stages use procedural drop chance 20%, except Stage 8 at 35%. Each Stage-8 clear independently rolls 5% for that Location's named item. A clear can grant both. Boss procedural chance is 100%, once per run. No enemy-by-enemy loot rolls are added.

| Source | Common | Uncommon | Rare | Epic | Legendary | Godlike |
|---|---:|---:|---:|---:|---:|---:|
| Ordinary / Elite | 60% | 25% | 10% | 4% | 0.9% | 0.1% |
| Boss | 0% | 0% | 60% | 30% | 9% | 1% |

All six slots have equal procedural weight. Owner revision 2026-10-28: Common / Uncommon / Rare / Epic / Legendary / Godlike give 1 / 1 / 2 / 2 / 3 / 3 ordinary stat affixes, maximum three; an authored special effect is separate. Rarity does not multiply affix values. First affix samples STR/VIT/AGI/DEX equally. Additional affixes sample the existing 12-stat pool equally, with replacement. Use `AffixPower=max(1,floor(ItemLevel/5+0.5))` and the coefficients in [Gear](../GameDesign/05_Gear.md); no new hidden quality roll or Location multiplier is applied.

| Source | Item | Fixed effect | First-discovery Collection |
|---|---|---|---|
| Location 2 Stage 8 | I002 Quarry Sigil / Печать карьера, Accessory | MaxDamage += 2 × resolved DEX | C006: permanent EXP ×1.05 |
| Location 3 Stage 8 | I003 Scout Charm / Талисман разведчика, Accessory | Accuracy ×2; Evasion ×2 | C007: permanent EXP ×1.05 |
| Location 4 Stage 8 | I004 Warden Heart / Сердце хранителя, Chest | MaxHealth ×1.5; Regeneration ×2 | C008: permanent VIT ×1.05 |

These items have no procedural affixes and belong to the ordinary run-equipment category. Details and stat-layer ordering are in [Items](Items.md); discovery/duplicate rules are in [Collections](Collections.md). Discovery bonuses persist even when the physical item is lost. Duplicate items advance C004, but never repeat their discovery bonus. I001–I003 compete for one Accessory slot, so they are build alternatives rather than three simultaneous mandatory upgrades.

C001 and C002 remain Location-1-specific. C004 includes eligible drops from all four Locations. Adding Locations does not silently replicate the first Location's Collection rewards. No future special-buff item system is activated by these named drops.

## Balance interpretation and acceptance

The ordinary enemy curve rises exponentially with depth, while EXP budgets and ordinary item levels grow much more slowly. Power synergies, permanent EXP rewards, stat multipliers, farming and repeated resets are therefore required growth sources. New named items emphasize scaling relationships instead of only larger flat stats. This is a selected starting calibration, not proof that all builds can reach D280 at an acceptable speed.

Structural verification covers all source profiles, finite stats, milestone placement, deterministic compression selections, Boss gates and choice counts. Actual bots must measure weak/strong build clear times, time to each reset purchase, defensive stalemates, hit-trigger scaling against groups and the value of flat gear in later Locations. Do not describe the previous stat-budget proxy forecast as a simulation of these Boss fights. If tests show a wall with no reasonable farming/reset route, tune these authored curves; do not remove required Bosses or grant debug progression to players.
