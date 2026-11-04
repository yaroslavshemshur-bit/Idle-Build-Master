# November world and item package — implementation contract

Status: authored catalog and static reference check complete; Unity compilation, runtime, campaign balance and art acceptance belong to the integration runner. Existing saves are intentionally incompatible with the new content hash and Collection rules version 3.

## World and loot

The production `GameContent.asset` has eight ordered Locations, ten ordinary Stages and one mandatory Boss each. Locations 05–08 use the four themes and ID bindings in [ArtMap](ArtMap.md). Their encounter formation is based on the accepted three-enemy Location 04 source profiles, with separate enemy IDs and each enemy HP, damage, and primary attribute coefficient multiplied by `2^(location-4)`. EXP budgets use the same factor. Item levels advance by 70 per Location, reaching 560 at the last boss. Boss timing and block phase multipliers retain the existing Location 04 pattern. This is a provisional difficulty curve: no claim of target clear time or late-build viability is made without campaigns.

Each Location has two named items. The first has a separate 5% roll after every completed ordinary battle of Stages 1–5; the second after every battle of Stages 6–10. Bosses have no named-item roll. The ordinary equipment roll remains independent. A named drop now rolls one of six ordinary rarities with the established weights `60/25/10/4/0.9/0.1`, gets the normal rarity-dependent number of ordinary affixes, and retains its fixed effect. Item level follows the encounter's source depth. Shop rarity upgrades affect the same rarity roll. Normal affix strength still follows item level, as in the existing gear rule.

| Location | First item / fixed property | Second item / fixed property | Build direction |
|---|---|---|---|
| 01 | Hobgoblin Bulwark: MaxDamage += 0.5 × Block | Goblin Warhorn: AttackSpeed ×1.15 | block conversion versus attack tempo |
| 02 | Quarry Sigil: MaxDamage += 2 × DEX | Quarry Mail: MaxHP ×1.20 | Dexterity damage versus survival |
| 03 | Scout Charm: Accuracy ×2, Evasion ×2 | Raider Blade: MaxDamage ×1.20 | accuracy/evasion versus direct damage |
| 04 | Warden Heart: MaxHP ×1.5, Regen ×2 | Citadel Greaves: Evasion ×1.15 | recovery versus avoidance |
| 05 | Amber Bough: MinDamage += 0.5 × Accuracy | Grove Crown: MaxHP ×1.25 | accuracy conversion versus HP |
| 06 | Frostguard: Block ×1.20 | Winterstep: Evasion ×1.20 | block mitigation versus avoidance |
| 07 | Sunstone Edge: MaxDamage += 2 × Strength | Solar Focus: Accuracy ×1.20 | Strength conversion versus hit reliability |
| 08 | Elder Root: Regen ×1.25 | Ruin Helm: MaxHP ×1.30 | sustain versus burst survival |

The first four items keep their established fixed effects. C005–C008 track their earlier-band first acquisition; C013–C024 track the 12 additional first acquisitions. C004 still credits every awarded equipment instance. The new collection rewards each grant one permanent EXP or Vitality ×1.05 after manual claim. Progress EXP tiers now run D10–560 with the existing factor `1 + 0.01*t` and once-per-account automatic award rule.

## Reference and balance boundary

The [Idle Superpowers armor reference](https://idle-superpowers.fandom.com/wiki/Armor) identifies six rarity classes; the repository's approved gear rules determine the actual affix count here. The [reference build list](https://idle-superpowers.fandom.com/wiki/Builds) shows that build viability can depend on combinations of powers, gear, and selected stats. Those pages are reference patterns, not a source for hidden coefficients. The 5% named-drop chance, effect values and 2× world curve are this project's tuning decisions.

At 5%, one targeted item has 22.62% chance to appear in five mandatory battles and 40.13% in ten; individual Stage bands contain up to 50 encounter slots, so a non-compressed run gives many more attempts. Compression intentionally reduces mandatory opportunities but farming remains possible. Each named roll is independent of the ordinary roll, preserving dual drops and separate C004 credit.

## Verification and remaining integration

`python Tools/IterationNov/check_world.py` passes: 8 Locations, 88 Stages, 808 encounters and reward profiles, six procedural and 16 named item definitions, nonempty/referenced loot tables, three-enemy maximum, 1–5/6–10 named bands, and RU/EN keys. The earlier runner error `Reward roll has missing or empty loot table` was caused by cloned Location 05–08 procedural table references; all four tables are now authored and included in this check. `CE12PublicationTests.PublishAcceptedFragments` now refuses to overwrite the eight-location asset with the old four-location publication. The one-shot authoring source is `Tools/IterationNov/expand_world.py`.

The [late headless comparison](LateProbe.md) covers Bosses 4–8 for three item/stat builds and current-version save roundtrips. The four new combat backgrounds are imported and bound with distinct GUIDs in `HeroScreenCatalog.asset`; map thumbnails use the matching background.

The integration runner and playable Editor scenarios are documented in [Editor testing](EditorTesting.md). The [late boss comparison](LateProbe.md) distinguishes prepared build performance from the time needed to earn that build. Dedicated item icons are available in the [approval sheet](Approval.md). The 12 approved sprites are bound in the equipment, world and collections catalogs.
