# Procedural equipment art — 24 PNGs

Status: production art prepared for owner review. The owner selected head revision V6 and authorized the other five slots at the same level of detail. Final full-set approval remains with the owner. No Unity integration is authorized.

![Six slots by four specializations](EquipmentFinal-6x4.png)

Files: `Final/`, 24 individual RGBA PNGs. Rows: weapon, head, chest, gloves, boots, accessory. Filename suffixes / columns: `attack`, `defense`, `attack_speed`, `accuracy`. Colors follow game stat icons: red, green, sky blue, golden yellow. Named unique equipment is excluded.

The sprites retain source resolution, cropped around visible alpha with a 2-pixel allowance for antialiasing. Alpha >= 8 locates the visible contour; RGBA values inside the crop are unchanged. This removes invisible exterior noise without applying an alpha threshold to the image itself. Files intentionally have different dimensions and aspect ratios. The sheet fits every sprite proportionally into the same 135 × 124 px icon area inside the existing 153 × 138 px Uncommon cell background, without distorting silhouettes.

Visual review: all 24 final PNGs inspected at cell scale and against black/white in `Production/EdgeReview.png`. A brown external haze on the speed head was removed with an image edit; the defensive gauntlet was revised to use a broad protective cuff and domed plate rather than looking like a recolored attack glove. Boots differ in sole weight, armor and profile; other slots use distinct constructions and broad stat-colored accents. No extra ornament or detail pass was added beyond V6's direction.

Generation: built-in image_gen, one sprite per call, using V6 as style reference. Exact initial prompts: `Production/Prompts.json`; subsequent corrections: `Production/Corrections.txt`. Full-resolution generated sources: `Production/Sources/`; selected source provenance: `Production/GeneratedSources.json`; crop dimensions and alpha counts: `Production/AlphaReport.json`. PowerShell 7 helpers `PrepareSprites.ps1` and `MakeFinalSheets.ps1` reproduce crops and contact sheets from saved sources; they do not generate new art.

Branch: `art/procedural-equipment-icons`. Worktree: `W:/Projects Ya/Idle Build Master/Equipment-Art-Worktree`. Base local dev: `8a7d0620f8b51d4028dc1775b0aad5ec15072595`. All changes are confined to `Docs/IterationNov/EquipmentIconConcepts/`. Assets, prefabs, catalogs and runtime code are untouched. Unity was not launched. Integration remains a separate owner command: `подключай`; `Арт согласован` ends the graphics stage only. Future sprite selection preserves percentage-stat priority, otherwise predominant stat; borderline cases remain for integration.
