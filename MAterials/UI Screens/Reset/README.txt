Reset UI assets v1 — 2026-10-29

Four separate RGBA PNGs are in Assets_v1/. Reset_Assets_v1.zip contains only those four files.
Created with built-in image_gen using the supplied Reset screen as a visual reference.
These are newly generated matching-style assets, not pixel-identical extracted source layers.
No Unity assets, prefabs, scenes, UI bindings or gameplay logic were changed.

EXPORT DIMENSIONS
reset_points_icon.png   256 x 256 — violet spiral currency; transparent padding.
reset_lock_icon.png     256 x 320 — closed gray padlock; transparent opening and padding.
reset_upgrade_row.png  1608 x 156 — empty beige row, aspect 10.3077:1.
reset_reward_panel.png  908 x 184 — empty cream/gold reward panel, aspect 4.9348:1.

The supplied reference is 851 x 1848. Approximate measured background rectangles:
upgrade row 804 x 78; reward panel 454 x 92. Exports are 2x these rectangles.
At the existing 1206 x 2622 reference Canvas these rectangles are approximately
1139.39 x 110.54 and 643.39 x 130.38 respectively; final screen layout remains pending.
Icon layout examples in the original reference: currency box 72 x 76, price currency
32 x 32, row lock box 34 x 50. Keep Preserve Aspect enabled; clear margins are intentional.

9-SLICE / UNITY IMPORT
For BOTH backgrounds use Left=48, Bottom=48, Right=48, Top=48 sprite pixels.
Texture Type Sprite (2D and UI), Single, Full Rect, PPU=100, alpha transparency enabled,
compression None, no mipmaps, Bilinear, Clamp, max texture size 2048.
Image.Type=Sliced, Fill Center=true. Do not scale the entire rectangle to change its width.
At original mockup half-size, pixelsPerUnitMultiplier=2 with referencePixelsPerUnit=100
gives 24px borders. At the existing 1206-wide Canvas use proportional border sizing.
Icons use Image.Type=Simple and Preserve Aspect=true, with zero sprite borders.
All borders, alpha bounds, source hashes and recommended layout sizes are in slicing.json.

VERIFICATION / PROVENANCE
QA/Preview_Reference_Sizes.png: actual mockup-size examples on light/dark checkerboards;
includes a separate 32px currency example. No text is baked into the delivered sprites.
QA/QA_9Slice.png: five width/height cases; all four 48px corners are pixel-identical.
Verified: four RGBA PNGs, clear outside rows/columns, fully opaque panel cores, no cropping.
Sources/ preserves every image_gen output unchanged; prompts.json preserves the four prompts.
Tools/package_assets.py reproduces export/QA with Pillow and NumPy. It only cleans alpha dust
(<8/255), restores near-opaque fill (>=248/255), trims/pads and resamples; it draws no new art.
Backgrounds first scale uniformly to height; their centers then resize with 9-slice.
Icons scale uniformly, preserving their generated silhouette aspect ratios.
Unity import, Editor compilation, Canvas rendering and screen implementation were not run.

GIT
Work isolated in feature/reset-screen-assets from dev c5f673f. Verified art-only increment
is committed and merged into dev with --no-ff; exact revisions are available in Git history.
The pre-existing dirty feature/powers-browser-layout checkout remains separate and untouched.
