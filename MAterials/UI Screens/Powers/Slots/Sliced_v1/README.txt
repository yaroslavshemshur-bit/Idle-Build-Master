30 PNG = 6 colors x 5 elements: card_base, icon_socket (frame + backing), nameplate, description, level_badge.
Visible objects retain source RGB. Cut contours are inset one pixel and antialiased using inward source colors to avoid matte halos.
Plain card interiors are estimated from exposed gradients and smoothed to eliminate baked shadow remnants; outside bevels are preserved.
Original Cleaned_v1 files are unchanged. PNGs have fully opaque interiors and transparent outer edges.
slicing.json records native positions, SHA256 source hashes and suggested Unity 9-slice borders L/B/R/T.
Borders are proposals visually checked in Preview_Independent_Layout.png, not an actual Unity import check.
Keep the icon socket square in layout. The socket includes both its frame and empty gradient backing.
Reassembled_Check contains native-size verification compositions. verification.json records comparison errors.
The comparison includes the deliberate correction of source interior opacity (251-254 -> 255).
No Unity assets or runtime code are changed. Re-run ../Tools/slice_power_slots.py with Pillow + NumPy.
