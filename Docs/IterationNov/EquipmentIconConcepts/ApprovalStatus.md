# Equipment art — head direction approval

Current status: owner selected revision 6 and authorized all remaining slots without increasing detail. The 24-PNG set is prepared for final owner review: see [Delivery.md](Delivery.md) and [EquipmentFinal-6x4.png](EquipmentFinal-6x4.png). Integration is not authorized. Earlier revision notes below are historical.

![Refined forms, revision 6](HeadApproval-RefinedV6.png)

Revision 6 explores flowing red crest, smoothly sculpted green protective helm, soft sky-blue ranger cap and golden-yellow archer hood. Curved forms, lighter edging and polished surfaces address the coarse geometry feedback while preserving varied archetypes and stat colors. See HeadRefinedV6-Notes.md and HeadRefinedV6-ExactPrompt.txt. Generated direction preview only; final transparent sprites and pixel-exact UI comparison remain pending.

![Fresh headgear direction, revision 5](HeadApproval-NewV5.png)

Revision 5 explores a red horned assault helmet, green protective bascinet, sky-blue feathered light cap and golden-yellow archer hood. Current game art guides rendering only, not geometry. See HeadNewV5-Notes.md and HeadNewV5-ExactPrompt.txt. Generated direction preview; final transparent sprites and pixel-exact comparison remain pending. Earlier revisions below are preserved for comparison.

![Different forms and volumes, revision 4](HeadApproval-VolumeV4.png)

Revision 4 retains revision 3's colors and moderate detail while separating the helmet structures: angular heavy red assault helm; wide enclosed green greathelm; swept-back light blue helmet; compact golden-yellow helmet with projecting visor. See HeadVolumeV4-Notes.md and HeadVolumeV4-ExactPrompt.txt. This is a generated direction preview; final transparent sprites and pixel-exact placement remain pending.

![Color and broad shapes, revision 3](HeadApproval-ColorV3.png)

Revision 3 restores broad stat-colored material panels: red attack, green defense, sky-blue attack speed, golden-yellow accuracy. Colors were checked against the current game's primary stat icons; the historical purple DEX concept is not the game's DEX color. See HeadColorV3-Notes.md and HeadColorV3-ExactPrompt.txt. This generated sheet is for direction approval, not final transparent sprite delivery or pixel-exact UI evidence.

![Simplified head concepts, revision 2](HeadApproval-SimpleV2.png)

Revision 2 uses built-in image_gen to simplify the silhouettes and remove ornament. It is a generated direction preview; its UI and dimensions are not pixel-exact evidence of game integration. The original deterministic comparison below remains the card-size reference. See HeadSimpleV2-Prompt.md for the generation brief and HeadSimpleV2-ExactPrompt.txt for the exact submitted prompt.

![Head approval on the existing equipment screen](HeadApproval.png)

The sheet reuses all four existing head drawings without repainting. Current art and concepts use the same Uncommon card, background, level and stats. Cards retain the screenshot's 372 × 440 pixel dimensions; alpha bounds are fitted proportionally within the same 135 × 124 pixel icon area. The lower row enlarges this area by 1.48. This is a composite of the existing screen, not a Unity capture of an implemented change.

Proposed correspondence (visual direction only):

| Family | Existing source |
| --- | --- |
| Attack | head_strength.png |
| Defense | head_vitality.png |
| Attack speed | head_agility.png |
| Accuracy — pending confirmation | head_dexterity.png |

The source filenames retain their historical stat names. After approval, final PNG names use `<slot>_<specialization>`, with slots `weapon`, `head`, `chest`, `gloves`, `boots`, `accessory` and proposed specializations `attack`, `defense`, `attack_speed`, `accuracy`. Final transparency trimming and edge cleanup remain part of production; this sheet does not declare the source concepts final.

Owner scope: 24 procedural icons, excluding named uniques. Store all art here until explicit `подключай`. `Арт согласован` ends graphics work and does not authorize integration. Future selection rule: percentage stat takes priority; otherwise use the predominant stat. Borderline choices are deferred to integration.

Worktree: `W:/Projects Ya/Idle Build Master/Equipment-Art-Worktree`, branch `art/procedural-equipment-icons`, based on local `dev` at `8a7d0620f8b51d4028dc1775b0aad5ec15072595`. Only this concept directory is changed. Assets, prefabs, catalogs and runtime code are untouched; Unity was not launched.

Rebuild the composite with PowerShell 7 and `MakeHeadApproval.ps1` in this folder.
