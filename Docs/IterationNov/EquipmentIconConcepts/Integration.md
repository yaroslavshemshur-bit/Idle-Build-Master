# Procedural equipment icon integration

Owner approved all art and authorized integration on 2026-11-04. Approved PNG sources and the 6 × 4 review sheet remain in this directory. No new art was generated during integration.

## Selection contract

Select a single affix from the item's existing stat list, without sorting or changing that list:

1. If any percentage (`Multiplier`) affixes exist, choose the largest percentage. Stored factors are comparable directly; subtracting 1 would preserve their order.
2. Otherwise, if any STR/VIT/AGI/DEX affixes exist, choose the largest of those four characteristics. Secondary stats cannot override a primary characteristic.
3. Otherwise, choose the largest supported secondary affix and map it to its family.
4. Equal values retain the first suitable stat in the item's list. Compare individual stat entries, not sums of unrelated bonuses.

| Family / file suffix | Primary | Secondary fallback |
| --- | --- | --- |
| Attack / `attack` | STR | MaxDamage, Block |
| Defense / `defense` | VIT | MaxHp, RegenPerSecond |
| Attack speed / `attack_speed` | AGI | AttackSpeedRating, Evasion |
| Accuracy / `accuracy` | DEX | Accuracy, MinDamage |

Owner explicitly assigned Block to Strength. Other secondary mappings follow the current `CombatStatResolver.Baseline` dependencies; in particular MinDamage comes from Dexterity. These are cosmetic associations and change no combat formulas.

The slot plus selected family chooses one of 24 sprites. Named items always use their existing authored art. Missing/empty stats or missing variant bindings use the existing definition icon, followed by the caller's slot placeholder. Empty slots retain their original faded placeholder and do not receive a specialization.

## Implementation and verification

`ProceduralEquipmentIconSelector` contains the read-only cosmetic policy. `EquipmentScreenCatalog.EquipmentSprite` is the shared lookup. Equipment and candidate comparison cards, reset preparation, reset carried-item results, and offline reward art use it. Offline offered items are projected with the same existing affix resolver before entering inventory; the optional preview port leaves existing shop-port implementations compatible. Saves, RNG, generation, values, rarity skins and unique item art are unchanged.

Imported assets: `Assets/Project/Art/UI/EquipmentIcons/ProceduralVariants/`, 24 byte-identical copies of the approved PNGs, each with a distinct GUID. Single sprites, centered pivot, full-rectangle mesh, alpha transparency, bilinear clamp filtering, no mipmaps, no texture compression, maximum import size 512. Source PNGs retain their original cropped resolution. No prefab layout changes.

Verification: `IntegrationChecks/EquipmentIcons.Checks.csproj` passed 217 standalone assertions covering policy boundaries, ties, secondary fallback, all serialized slot/family/GUID bindings, approved PNG bytes, importer metadata, named/empty/legacy fallback and shared view routing. Actual Domain and Application sources compiled; Unity catalog types are stubbed only for this executable. `EquipmentIcons.FullCompile.csproj` separately compiled all production script sources against installed Unity/package assemblies: 0 errors, 0 warnings. It reads existing dependency DLLs and does not launch or control Unity. Exact commands and environment are in `IntegrationChecks/Validation.txt`. This does not claim Unity import, EditMode, Play Mode or owner visual acceptance of the integrated game.

Branch: `art/procedural-equipment-icons`, worktree `W:/Projects Ya/Idle Build Master/Equipment-Art-Worktree`. Local dev through `7b61884` was merged into the worker branch first to preserve the accepted reset changes. No merge back into dev was performed; integration review remains with the managing chat.
