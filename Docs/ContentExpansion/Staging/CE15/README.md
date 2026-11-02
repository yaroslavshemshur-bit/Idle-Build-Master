# CE15 art delivery

33 ready images: 24 newly generated cores + 9 technical crops. Definitive references: ArtManifest.json (id/path/GUID/fileID/hash). Existing art is unchanged. Production wiring belongs to CE16.

Core subjects: P011 dragon/flame/shield, P012 crown/mind eye, P013 banded fist, P014 axe, P015 feline, P016 spider, P017 eagle, P018 stone body, P019 spiked armor, P020 crippling beetle curse, P021 lotus shield, P022 healing heart/leaves, P023 ruby heart/fangs, P024 mirror veil, P025 cursed crystal. I002 amber quarry pendant, I003 compass/feather charm, I004 ruby warden heart. Boss2 bronze mining overseer; Boss3 teal raider captain; Boss4 charcoal/burgundy fortress warden. Location02 ochre quarry;03 slate/teal pass;04 ash-gray citadel.

Built-in image_gen used for every core. No external stock or paid download. Original outputs retained under MAterials/UI Screens/ContentExpansion/CE15/Sources; GenerationSources.json records their initial generated-image paths for provenance only. export_art.py prefers repository source copies; no dependency on those cache paths once sources are present.

Technical export uses existing Sharp 0.35.5 (path configured in scripts), not new imaging dependency. Crop only alpha bounds; Lanczos3 proportional resampling, 16px safe padding. Icons512², bodies1024², backgrounds1536². No native-detail claim for resampled sources. Portraits512²; location cards768×512/stage768×288. Preserve generated alpha; no white/black background removal, chroma key, repainting or shape edits. Sources are immutable.

Reproduce from repository root:

```powershell
python Docs/ContentExpansion/Staging/CE15/export_art.py
node Docs/ContentExpansion/Staging/CE15/derive_art.cjs
node Docs/ContentExpansion/Staging/CE15/check_art.cjs
```

Single Sprite import: fileID21300000, Bilinear, Clamp, no mipmaps, sRGB, uncompressed default, alpha transparency. IDs/GUIDs deterministic. Per-platform memory/performance is CE22; source PNGs are not runtime duplicates.

Five actual timed effect aliases are in manifest: P013.str, P016.as/P016.ev, P020.debuff, P021.as reuse semantic Power art, existing stun retained. Distinction of AS/Evasion comes from localized description/stat labels, not invented new mechanic. Existing body families can represent B/F/A/S/E with modest location palette and elite scale; do not assign one boss image to every ordinary enemy. Existing R18 motion/attack effect remains presentation-only, not simulation timing.

Visual QA: ContactSheet.png (dark surround) and SmallScale64.png (light tiles), viewed by artist agent and core sheet independently by manager. 33/33 automated size/alpha checks (ArtChecks.json). Portrait boundaries are intentionally framed crops, full-body/core icons have zero alpha at outer edges and soft antialiasing. Small icons remain distinct at64px. No baked text/UI/watermarks. No claim of Unity import, Play/device rendering or final owner acceptance here; CE16/CE22 perform integration checks.
