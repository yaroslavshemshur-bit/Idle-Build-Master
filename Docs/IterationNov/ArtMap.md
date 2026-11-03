# World expansion art map — 2026-11-03

The content package uses stable `location-05` through `location-08` IDs. Each has stages `stage-01`…`stage-10`, a `boss`, encounters `encounter-001`…`encounter-100` and `boss-encounter`. Ordinary enemy IDs copy the suffix of Location 04 (`slot-NNN.<role>-<position>`); the boss ID is listed below. A battle contains at most three enemies. Content integration owns `GameContent.asset`, item/Collection IDs, gameplay rules and production catalog bindings. The art chat supplied the new mob sprites and portraits.

| Location | Theme / available background | Boss ID | First item, stages 1–5 | Second item, stages 6–10 |
|---|---|---|---|---|
| 05 | Янтарная роща / `Cheerful Autumn Forest Battlefield.png` | `location-05.amber-keeper` | `amber-bough` | `grove-crown` |
| 06 | Снежная долина / `Snowy Evergreen Battle Landscape.png` | `location-06.frost-guardian` | `frostguard` | `winterstep` |
| 07 | Долина солнечного камня / `Cartoon Desert Canyon Game Background.png` | `location-07.sunstone-titan` | `sunstone-edge` | `solar-focus` |
| 08 | Долина древних руин / `Peaceful Ruined Arch Countryside.png` | `location-08.ruin-sentinel` | `elder-root` | `ruin-helm` |

For Loc 01–04 the first/second item IDs are: `hobgoblin-bulwark` / `goblin-warhorn`, `quarry-sigil` / `quarry-mail`, `scout-charm` / `raider-blade`, `warden-heart` / `citadel-greaves`. Item icons and Collection icons use those same IDs. The content package gives every named item ordinary rarity-based affixes plus its fixed effect.

Binding contract: `WorldScreenCatalog` uses `portrait.<enemy-id>` and `<enemy-id>` for mob portrait/combat sprite; `portrait.<boss-id>` and `<boss-id>` for boss; `location.thumbnail.<location-id>` and `location.stage.<location-id>` for map cards; the combat backdrop is selected by location ID. The first four location sprites remain as they are. New enemies may reuse a themed archetype per role, but no Location 04 art should be displayed as new world art after the new assets are ready.

The four listed backgrounds are now imported as `Assets/Project/Art/UI/ContentExpansion/location05_background.png` through `location08_background.png` with matching `.meta` files and bound in `HeroScreenCatalog.asset` and `WorldScreenCatalog.asset`. All eight combat backdrop GUIDs are distinct. The new World map cards currently use the same background as their corresponding combat scene until dedicated thumbnails arrive.

## Enemy art handoff

New battle figures use `Assets/Project/Art/UI/EnemySprites/enemy_lNN_ROLE.png`; derived head portraits use `Assets/Project/Art/UI/EnemyPortraits/portrait_lNN_ROLE.png`. `NN` is `05`–`08`; `ROLE` is `basic`, `fast`, `swarm`, `armored`, `elite_armored`, or `boss`. All 1084 ordinary/boss IDs are now bound in `HeroScreenCatalog.asset`; their 1084 body and 1084 portrait rows are bound in `WorldScreenCatalog.asset` under `<enemy-id>` and `portrait.<enemy-id>`. One family image serves all IDs of that role in its location. `bind_enemy_art.ps1` reproduces these GUID bindings.

| Location | basic | fast | swarm | armored | elite_armored | boss |
|---|---|---|---|---|---|---|
| 05 | Amber kobold forager | Fox raider | Amber beetle | Bark guardian | Antlered grove guard | Amber stag king |
| 06 | Frost goblin | Mountain hare | Snow imp | Shield ram | Yeti guard | Glacier troll chieftain |
| 07 | Lizard raider | Fennec scout | Sand scorpion | Tortoise mercenary | Sunstone knight | Solar stone colossus |
| 08 | Skeleton footman | Shadow acolyte | Stone idol | Bronze guardian | Rune sentinel | Ruin monarch |

The 24 figures were generated individually with built-in imagegen, cropped to their alpha contours, then downsampled with high-quality bicubic filtering to a maximum of 252 opaque pixels on the long side plus 2 px transparent allowance per side. This gives roughly 2–3 source pixels per displayed pixel at 80–110 px actor height and reduces the severe 1024-to-80 minification seen in the first L5 player capture. `Downsample80Comparison.png` compares the original L05 basic (left) and prefiltered sprite (right), both bilinear-rendered at 80 px. The Unity sprite importer uses a custom bottom-center pivot, so the actor's foot anchor survives the crop; the existing combat layout scales from `VisibleBounds`, which defaults to the full imported sprite for these new assets. Portraits retain their larger source crops. `ArtQA.json` records source alpha bounds and final dimensions; `CombatScaleReview.png` shows all 24 at 110 px over the four assigned backgrounds; `PortraitReview.png` shows all portrait crops. The source images' original edge contact does not affect the final transparent boundary, but no original pixel outside the generated frame can be recovered. These are asset checks, not Unity Play or device validation. `prepare_enemy_art.ps1` reproduces processing from the generated originals. Background files and bindings remain owned by content integration.

Twelve additional unique item icons have a separate approval package in `ItemArtCandidates/ApprovalBoard.png`, with Russian captions, equipment slots, 64 px samples, twelve transparent PNGs, and `QA.json`. Ten are extracted from one built-in imagegen atlas; Goblin Warhorn (Head) and Quarry Mail (Chest) use two supplementary generated originals. The previous Scout Charm and Warden Heart candidates were removed because those items already had dedicated art. A stray atlas speck below Grove Crown was excluded. Their thick outline and broad shading match the existing Hobgoblin Bulwark icon at small size. They are not yet bound to production catalog assets; the current slot icons remain for the test build pending owner approval.

Production `HeroScreenCatalog.asset` and `WorldScreenCatalog.asset` now bind all 1,444 authored Location 05–08 enemy IDs, including definitions retained outside the current three-enemy formations. Each has a battle figure and portrait; the static checker verifies catalog GUIDs against the imported `.meta` files. `Tools/IterationNov/bind_enemy_art.py` fills missing entries. The catalog uses each full source sprite rect; Unity visual review must confirm the intended scale and crop.
