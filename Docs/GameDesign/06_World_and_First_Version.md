# World and first complete version

**November 2026 update:** [World and item package](../IterationNov/WorldItems.md) supersedes the four-location content boundary and D280 terminal behavior below. This file remains the v1 design record.

**Status:** selected v1 design baseline, 2026-10-09. The owner explicitly delegated finalizing outstanding rules and authoring the small complete progression chain. Behavior below is settled for implementation; numbers are initial tuning values and still require gameplay bot validation.

## Authority and scope

This document selects the previously proposed behavior in [Reset Formulas and Forecast](../Economy/03_Reset_Formulas_and_Forecast.md) and connects it to [Locations 2–4](../Content/Locations_02_04.md). It supersedes older wording that leaves these choices open or requires further owner confirmation. It does not claim implementation or playable balance validation.

The first complete content set contains four Locations, 40 ordinary Stages, four mandatory Bosses, the existing 25-Power library and four named run items. No new resource currency, crafting, Challenge, Mastery, Slayer/Hunting or future special-buff item system is required.

## Selected rules

| Topic | V1 rule |
|---|---|
| Reset start | Every run starts at Location 1, Stage 1. Later start points are deferred. |
| Run gear | Independent retention roll for each equipped instance, at most six; no inventory/storage (owner revision 2026-10-28). New drops use manual replace/sell for EXP based on the item's source Location; formula pending (later clarification). Named items use the same retention chance. Surviving items keep their slots and identity. |
| Retention chance | `1-0.9^n`, with exact 100% at level 94; no retention from item lock or Collection discovery. |
| Portable Powers | Current-run owned Powers selected up to purchased capacity; carried ownership excludes them from normal and fixed offers. No milestone grant is consumed by carryover. |
| Empty Power credit | Keep it dormant/non-blocking; resolve the earliest eligible credit. A fixed offer whose options are all owned cannot block later normal offers. No random replacement of fixed options. |
| Overkill | Next living target in normal target order, then next ordinary battle. Use the packet/mitigation/limit rules in the formula specification. |
| Overkill stop | Stop at a required Boss, an actionable Power choice, manual navigation/reset/downed boundary, or after the cross-battle budget. Auto Push OFF prevents chaining into repeat farm battles. |
| Compression | Only ordinary fights are reduced. Sample `ceil(10*i/R)` of the ten source slots, with `R=max(1,10-n)`. No skipped rewards or Collection credit. |
| Compression timing | Snapshot required count when entering a Stage; purchases do not finish the current Stage retroactively. A re-entered unfinished Stage retains its existing required count and credited progress. |
| Fixed Bosses | Each run must actually defeat each Boss to access the next Location. No offline or Overkill Boss clear. Rewards pay once per run. |
| Permanent upgrades | Adopt every formula, cost, cap, gate and application rule from the v0.2 formula specification as initial v1 balance. |

For clarity, an "ordinary battle" may internally be represented by an Encounter object. An Elite ordinary battle is not a fixed Boss gate. Enemy count does not multiply clear credit or the battle's EXP budget.

## Complete access chain

| Event | Permanent result |
|---|---|
| Location 1 progress 72 | Reset action becomes available; current-run D must reach 50 for a nonzero payout |
| First reset | P004 enters PowerDex; EXP Multi and Portable Powers become purchasable |
| First reset + any recorded downed state | Death Regeneration becomes purchasable |
| Boss 1 first account clear | Four stat-purchase multipliers and Choosable Powers become purchasable |
| C002 tier 3 (100 credited Hobgoblin Guard clears) | Portable Equip becomes purchasable |
| Boss 2 first account clear | Stage Compression becomes purchasable |
| Boss 3 first account clear | Overkill becomes purchasable |
| First Overkill purchase | Overkill Limit becomes purchasable |
| Boss 4 first account clear | Four Stat Amplifiers become purchasable |

Access survives resets; it does not grant a free upgrade level. Boss 1 can be beaten before the first reset; the account records access even if the currency balance is zero. No access route requires the upgrade it unlocks. C002 can be farmed online or through the existing eligible offline target and does not require gear retention.

## World navigation and milestones

Each Location has ten ordinary Stages followed by its Boss. Within the run, advance only through completed previous Stages and Boss gates. Discovered world information persists, but it does not make a reset run's later Stages immediately selectable/farmable. Already unlocked current-run ordinary Stages can be revisited. Required Boss rewards cannot be farmed again within the same run.

Use normalized progress P=0..100 separately from physical fight count:

```
SourceDepth(loc,P) = 70*(loc-1) + 1 + 69*P/100
RewardDepth = floor(highest credited SourceDepth this run)
MilestoneProgress(loc,D) = ceil(100*(D-(70*(loc-1)+1))/69)
```

Location 1 keeps all its existing milestone positions, including its explicitly authored first choice at P=2. Entering a newly accessible Location alone gives neither depth credit nor an EXP/Power reward. Ordinary completed source profiles advance progress; a Boss is a separate clear at the Location's final depth. Crossed milestones resolve in ascending order, with permanent unlocks before choice generation.

Ordinary Power choices after the starter are at reached depths 51,101,151,201,251. The first-ever run additionally keeps its existing P=44 / D≈31 choice. Consequently a full first run grants seven choices; a later full run grants six plus carried Powers. There are no free extra choices just for entering a Location or killing a Boss.

Progress EXP has 28 authored tiers at D=10,20,...280. Tier t=D/10 grants permanent factor `1+0.01*t` exactly once per account; the approved early factors D10–70 are preserved. This is the explicit finite 28-tier calibration; future content must author future tiers.

**Owner decision, 2026-11-02 (CE13): automatic application for all D10–280.** Pay the triggering battle using the previously active bonuses, then automatically record and apply every newly crossed Progress tier in ascending order. The new bonuses affect subsequent payouts, not the triggering battle retroactively. Persist the award markers and their effects atomically with the clear transaction; compression may cross several tiers, each applied once. No pending manual Progress claim, claim command, button or new screen is required. Reset preserves the account bonuses; reload/decode, repeated clear/command processing and repeat farming never grant an already awarded tier again. Collection rewards retain their existing manual claim rules.

The CE13 audit of base 33357c77 found no implemented early D10–70 account/grant/factor path. The former statement that the first-seven implementation already existed is superseded: CE13 implements the full D10–280 automatic path while preserving the authored early values. This decision changes the acquisition method, not the approved factors or other economy coefficients.

## After Boss 4

Depth 280 is the current authored-content boundary, not the end of the account loop. Mark the Location complete. Auto Push has no fifth destination and stops; retain the completed Boss state until the player navigates or resets. The player can select any accessible ordinary Stage for farm/offline use, pursue Collections, reset, and test new builds/upgrades. Do not repeatedly grant Boss 4 rewards or silently teleport to Stage 10.

At D=280, base reset payout is 398,107 before Collection factors. This supports a first portable, Overkill, retention and repeated-run improvements. A first Amplifier costs 1,000,000, so saving across a few deep resets is valid. The second portable costs 1e9 and is intentionally not a practical target of this small slice; do not present thousands of identical final-Boss resets as its intended unlock journey. Larger content will extend that progression.

## Delivery boundary

### Фоны будущих локаций

По решению владельца от 2026-10-31 изображения в [MAterials/UI Screens/Backgrounds](<../../MAterials/UI Screens/Backgrounds/>) — визуальные заготовки **будущих локаций** для расширения мира. Рабочие названия соответствуют темам генерации:

| Будущая локация | Файл фона |
|---|---|
| Amber Grove / Янтарная роща | [Cheerful Autumn Forest Battlefield.png](<../../MAterials/UI Screens/Backgrounds/Cheerful Autumn Forest Battlefield.png>) |
| Frostvale / Снежная долина | [Snowy Evergreen Battle Landscape.png](<../../MAterials/UI Screens/Backgrounds/Snowy Evergreen Battle Landscape.png>) |
| Sunstone Basin / Долина солнечного камня | [Cartoon Desert Canyon Game Background.png](<../../MAterials/UI Screens/Backgrounds/Cartoon Desert Canyon Game Background.png>) |
| Elderstone Vale / Долина древних руин | [Peaceful Ruined Arch Countryside.png](<../../MAterials/UI Screens/Backgrounds/Peaceful Ruined Arch Countryside.png>) |
| Ember Plain / Пепельная равнина | [Calm Volcanic Plain Battle Stage.png](<../../MAterials/UI Screens/Backgrounds/Calm Volcanic Plain Battle Stage.png>) |

Номера, порядок открытия, противники, боссы, награды и баланс этих локаций пока не определены. Наличие фонов не расширяет текущую цепочку локаций 01–04 и не назначает им замену. Перед подключением нужны проверка стиля и композиции на боевом макете с шестью врагами и боссом, затем интеграция и проверка в Unity; эта запись не означает, что проверки выполнены.

### Текущий объём поставки

Design includes enemy/stat/reward profiles, all milestone placements, Boss parameters, named drops and the missing stat-unlocked Power effect definitions. Runtime/Unity assets still require implementation. Actual clear time, economy pace and viable builds must be measured by bots; mathematical coverage of the access graph is not proof of combat reachability.
