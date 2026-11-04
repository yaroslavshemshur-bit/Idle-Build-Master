# Equipment art — head direction approval

Status: awaiting owner approval of the simplified revision 2 and the proposed Accuracy family. The owner flagged the original direction as too detailed and divergent from the game's style. Do not produce the other slots yet.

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
