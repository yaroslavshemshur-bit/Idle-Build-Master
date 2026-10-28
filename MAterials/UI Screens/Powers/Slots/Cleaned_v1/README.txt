Six blank Power choice slot backgrounds, 2026-10-28.

power_slot_tier_1_grey.png
power_slot_tier_2_green.png
power_slot_tier_3_blue.png
power_slot_tier_4_purple.png
power_slot_tier_5_gold.png
power_slot_tier_6_red.png

Each PNG is 1608 x 408 RGBA with a transparent outer margin.
Frames, nameplates, description panels and level badges are retained;
all text and illustrations are removed. These are whole-card backgrounds,
not separately layered or 9-sliced UI components.

Hidden regions were reconstructed using built-in image_gen. These outputs
approximate the supplied flattened artwork; they are not pixel-identical
mechanical extractions. Original reference files remain unchanged one level up.
generation.json contains the prompts and retained local generated-image paths.

package.ps1 runs in Windows PowerShell 5.1 and requires those local generated
images. It crops exterior artifacts, normalizes the six cards to the same size,
exports the PNGs, checks alpha/margins, and creates preview.jpg.
verification.json records the actual checks. The sibling ZIP contains PNGs only.

This increment does not import sprites into Unity or implement the screen.
