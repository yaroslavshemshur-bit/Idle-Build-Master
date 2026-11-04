# Procedural equipment art — 24 PNGs

Status: owner approved all 24 PNGs and authorized integration. The owner selected head revision V6 and the other five slots at the same level of detail. Current selection contract, implementation and verification: [Integration.md](Integration.md). The rest of this page records the art delivery.

![Six slots by four specializations](EquipmentFinal-6x4.png)

Files: `Final/`, 24 individual RGBA PNGs. Rows: weapon, head, chest, gloves, boots, accessory. Filename suffixes / columns: `attack`, `defense`, `attack_speed`, `accuracy`. Colors follow game stat icons: red, green, sky blue, golden yellow. Named unique equipment is excluded.

The sprites retain source resolution, cropped around visible alpha with a 2-pixel allowance for antialiasing. Alpha >= 8 locates the visible contour; RGBA values inside the crop are unchanged. This removes invisible exterior noise without applying an alpha threshold to the image itself. Files intentionally have different dimensions and aspect ratios. The sheet fits every sprite proportionally into the same 135 × 124 px icon area inside the existing 153 × 138 px Uncommon cell background, without distorting silhouettes.

Visual review: all 24 final PNGs inspected at cell scale and against black/white in `Production/EdgeReview.png`. A brown external haze on the speed head was removed with an image edit; the defensive gauntlet was revised to use a broad protective cuff and domed plate rather than looking like a recolored attack glove. Boots differ in sole weight, armor and profile; other slots use distinct constructions and broad stat-colored accents. No extra ornament or detail pass was added beyond V6's direction.

Generation: built-in image_gen, one sprite per call, using V6 as style reference. Exact initial prompts: `Production/Prompts.json`; subsequent corrections: `Production/Corrections.txt`. Full-resolution generated sources: `Production/Sources/`; selected source provenance: `Production/GeneratedSources.json`; crop dimensions and alpha counts: `Production/AlphaReport.json`. PowerShell 7 helpers `PrepareSprites.ps1` and `MakeFinalSheets.ps1` reproduce crops and contact sheets from saved sources; they do not generate new art.

Art delivery branch: `art/procedural-equipment-icons`. Worktree: `W:/Projects Ya/Idle Build Master/Equipment-Art-Worktree`. Art base local dev: `8a7d0620f8b51d4028dc1775b0aad5ec15072595`. At art delivery, changes were confined to this concept directory and Unity was not launched. The owner subsequently authorized integration and clarified selection rules; [Integration.md](Integration.md) supersedes that historical integration gate.
