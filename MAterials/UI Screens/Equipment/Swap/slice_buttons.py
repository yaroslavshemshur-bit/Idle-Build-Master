"""Deterministic extraction of the owner's RGBA button sheet; source stays untouched."""
from pathlib import Path
from collections import deque
import hashlib
import json
from PIL import Image, ImageFilter, ImageDraw
import numpy as np

ROOT = Path(__file__).resolve().parent
SOURCE = ROOT / 'Glossy Red Gold and Green Buttons.png'
OUT = ROOT / 'Sliced_v1'
ART = ROOT.parents[3] / 'Unity Project [Idle build master]' / 'IdleRPGBuildMaster' / 'Assets/Project/Art/UI/EquipmentSwap/Owner'


def extract(sheet, bounds):
    im = sheet.crop(bounds)
    pixels = np.array(im)
    mask = pixels[:, :, 3] > 8
    seen = np.zeros(mask.shape, dtype=bool)
    components = []
    for y, x in zip(*np.where(mask)):
        if seen[y, x]:
            continue
        pending = deque([(y, x)])
        seen[y, x] = True
        component = []
        while pending:
            py, px = pending.popleft()
            component.append((py, px))
            for ny, nx in ((py-1, px), (py+1, px), (py, px-1), (py, px+1)):
                if 0 <= ny < mask.shape[0] and 0 <= nx < mask.shape[1] and mask[ny, nx] and not seen[ny, nx]:
                    seen[ny, nx] = True
                    pending.append((ny, nx))
        components.append(component)
    largest = max(components, key=len)
    keep = np.zeros(mask.shape, dtype=np.uint8)
    for y, x in largest:
        keep[y, x] = 255
    # Keep the original smooth alpha edge, but remove detached specks in the source.
    support = np.array(Image.fromarray(keep).filter(ImageFilter.MaxFilter(5))) > 0
    pixels[~support] = 0
    return Image.fromarray(pixels)


def main():
    OUT.mkdir(exist_ok=True)
    ART.mkdir(parents=True, exist_ok=True)
    sheet = Image.open(SOURCE).convert('RGBA')
    crops = [(8, 206, 728, 510), (728, 206, 1448, 510), (1448, 206, 2168, 510)]
    manifest = {'source': SOURCE.name, 'sha256': hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
                'canvas': [720, 304], 'unityBorderLBRTop': [94, 88, 94, 88], 'sprites': []}
    preview = Image.new('RGB', (920, 620), '#e7ddc9')
    draw = ImageDraw.Draw(preview)
    for i, (name, bounds) in enumerate(zip(('sell', 'equipment', 'equip'), crops)):
        button = extract(sheet, bounds)
        filename = 'swap_button_' + name + '.png'
        button.save(OUT / filename)
        button.save(ART / filename)
        manifest['sprites'].append({'file': filename, 'crop': bounds, 'alphaBounds': button.getbbox()})
        # Inspect the extracted alpha edges against both light and dark backgrounds.
        for j, bg in enumerate(('#e7ddc9', '#172135')):
            x, y = j*460+24, i*200+28
            preview.paste(Image.new('RGB', (420, 170), bg), (x-8, y-8))
            scaled = button.resize((400, 169), Image.Resampling.LANCZOS)
            preview.paste(scaled, (x, y), scaled)
        draw.text((28, i*200+10), filename, fill='#172135')
    preview.save(OUT / 'Preview_Buttons.png')
    (OUT / 'slicing.json').write_text(json.dumps(manifest, indent=2), encoding='utf-8')
    print(json.dumps({'sprites': len(manifest['sprites']), 'sourceUnchanged': hashlib.sha256(SOURCE.read_bytes()).hexdigest() == manifest['sha256'], 'art': str(ART)}))


if __name__ == '__main__':
    main()
