"""Deterministic export/QA of the four image_gen sprites. Pillow + NumPy.

No artwork is drawn here: trim transparent margins, normalize generator alpha,
resample icons uniformly and resize backgrounds with protected 9-slice corners.
Run from any directory. Sources remain unchanged.
"""
from pathlib import Path
import hashlib
import json
import zipfile
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Assets_v1'
QA = ROOT / 'QA'
SPECS = {
    'reset_points_icon': {'size': (256, 256), 'reference_use': (72, 76), 'border': (0, 0, 0, 0)},
    'reset_lock_icon': {'size': (256, 320), 'reference_use': (34, 50), 'border': (0, 0, 0, 0)},
    'reset_upgrade_row': {'size': (1608, 156), 'reference_use': (804, 78), 'border': (48, 48, 48, 48)},
    'reset_reward_panel': {'size': (908, 184), 'reference_use': (454, 92), 'border': (48, 48, 48, 48)},
}


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def normalize_export(source):
    image = Image.open(source).convert('RGBA')
    data = np.array(image)
    alpha = data[:, :, 3]
    # Imagegen's fully filled core is 253/255; background specks are <= 7/255.
    # Keep actual edge coverage; do not binary-threshold the silhouette.
    alpha = np.where(alpha < 8, 0, np.where(alpha >= 248, 255, alpha)).astype('uint8')
    data[:, :, 3] = alpha
    data[alpha == 0, :3] = 0
    cleaned = Image.fromarray(data)
    box = cleaned.getchannel('A').getbbox()
    return cleaned.crop(box), box, list(image.size)


def nine_slice(image, size, border):
    left, bottom, right, top = border
    sw, sh = image.size
    dw, dh = size
    assert dw >= left + right and dh >= top + bottom
    assert sw > left + right and sh > top + bottom
    sx, sy = (0, left, sw-right, sw), (0, top, sh-bottom, sh)
    dx, dy = (0, left, dw-right, dw), (0, top, dh-bottom, dh)
    result = Image.new('RGBA', size)
    for y in range(3):
        for x in range(3):
            patch = image.crop((sx[x], sy[y], sx[x+1], sy[y+1]))
            target = (dx[x+1]-dx[x], dy[y+1]-dy[y])
            if patch.size != target:
                patch = patch.resize(target, Image.Resampling.LANCZOS)
            result.paste(patch, (dx[x], dy[y]))
    return result


def checkboard(size, light=True):
    base = Image.new('RGBA', size, '#eee6db' if light else '#1b2434')
    draw = ImageDraw.Draw(base)
    for y in range(0, size[1], 12):
        for x in range(0, size[0], 12):
            if (x//12 + y//12) % 2:
                draw.rectangle((x, y, x+11, y+11), fill='#d9cdbf' if light else '#29364b')
    return base


def label(draw, xy, text, fill='#17233b'):
    draw.text(xy, text, font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf', 19), fill=fill)


def main():
    OUT.mkdir(exist_ok=True)
    QA.mkdir(exist_ok=True)
    metadata = {'reference_size_px': [851, 1848], 'reference_measurements': 'Approximate bounds measured from the supplied flattened mockup; backgrounds exported at 2x.',
                'border_order': 'Unity Left, Bottom, Right, Top; values are sprite pixels', 'pixels_per_unit': 100,
                'import': {'texture_type': 'Sprite (2D and UI)', 'sprite_mode': 'Single', 'mesh_type': 'Full Rect', 'mipmaps': False, 'compression': 'None', 'filter_mode': 'Bilinear', 'wrap_mode': 'Clamp', 'max_texture_size': 2048, 'alpha_is_transparency': True},
                'notes': ['Backgrounds: Image.Type=Sliced, Fill Center=true; borders fixed while center/edge strips stretch.', 'At half-size reference use, scale borders to 24px (pixelsPerUnitMultiplier=2 with the existing referencePixelsPerUnit=100 Canvas).', 'Icons: Image.Type=Simple, Preserve Aspect=true; reference_use_px is a layout box, never distort the silhouette.', 'No Unity import, scene assembly or gameplay connection in this increment.'], 'assets': {}}
    images = {}
    for name, spec in SPECS.items():
        source = ROOT / 'Sources' / (name + '.png')
        image, crop, original_size = normalize_export(source)
        size = spec['size']
        if 'icon' in name:
            # Uniform scale; equal visual clear space, no aspect distortion.
            max_size = (size[0]-32, size[1]-32)
            image.thumbnail(max_size, Image.Resampling.LANCZOS)
            result = Image.new('RGBA', size)
            result.paste(image, ((size[0]-image.width)//2, (size[1]-image.height)//2))
        else:
            # First match height uniformly. Then adjust only the middle width.
            h = size[1]-4
            w = round(image.width*h/image.height)
            image = image.resize((w, h), Image.Resampling.LANCZOS)
            padded = Image.new('RGBA', (w+4, h+4))
            padded.paste(image, (2, 2))
            result = nine_slice(padded, size, spec['border'])
        path = OUT / (name + '.png')
        result.save(path)
        a = np.array(result.getchannel('A'))
        assert result.mode == 'RGBA' and result.size == size
        assert a.min() == 0 and a.max() == 255
        assert np.max(a[0, :]) == np.max(a[-1, :]) == np.max(a[:, 0]) == np.max(a[:, -1]) == 0
        if 'icon' not in name:
            assert a[60:-60, 60:-60].min() == 255, name + ' panel core must be opaque'
        metadata['assets'][name] = {'file': 'Assets_v1/'+path.name, 'size_px': list(size), 'aspect_ratio': size[0]/size[1],
            'reference_use_px': list(spec['reference_use']), 'at_1206x2622_canvas_px': [round(v*1206/851, 2) for v in spec['reference_use']],
            'border_lbrt_px': list(spec['border']), 'alpha_bbox_px': list(result.getchannel('A').getbbox()), 'source_size_px': original_size,
            'source_crop_px': list(crop), 'source_sha256': digest(source), 'sha256': digest(path), 'rgba': True,
            'transparent_outer_rows_and_columns': True, 'opaque_core': 'icon' not in name}
        images[name] = result

    # Review at actual mockup size, both light/dark transparency backing.
    contact = Image.new('RGBA', (1040, 660), '#eee6db')
    draw = ImageDraw.Draw(contact)
    label(draw, (20, 12), 'RESET ASSETS - native reference proportions; exported PNGs are separate')
    for index, light in enumerate((True, False)):
        y = 46 + index*285
        contact.alpha_composite(checkboard((1000, 265), light), (20, y))
        ink = '#17233b' if light else '#ffffff'
        label(draw, (36, y+8), '72x76 icon box | 34x50 lock box | 804x78 row | 454x92 reward', ink)
        for name, pos in [('reset_points_icon', (40, y+53)), ('reset_lock_icon', (135, y+62))]:
            icon = images[name].copy()
            icon.thumbnail(SPECS[name]['reference_use'], Image.Resampling.LANCZOS)
            contact.alpha_composite(icon, pos)
        row = nine_slice(images['reset_upgrade_row'], (1608, 156), (48,48,48,48)).resize((804,78), Image.Resampling.LANCZOS)
        contact.alpha_composite(row, (202, y+48))
        reward = images['reset_reward_panel'].resize((454,92), Image.Resampling.LANCZOS)
        contact.alpha_composite(reward, (40, y+151))
        # Actual small price icon as a separate transparent overlay QA sample.
        icon = images['reset_points_icon'].copy()
        icon.thumbnail((32,32), Image.Resampling.LANCZOS)
        contact.alpha_composite(icon, (550, y+178))
        label(draw, (599, y+183), '32px currency readability', ink)
    contact.convert('RGB').save(QA/'Preview_Reference_Sizes.png')

    # Explicit protected-corner check at changed width AND changed height.
    cases = [('reset_upgrade_row', [(1608,156),(1100,156),(1608,210)]), ('reset_reward_panel', [(908,184),(600,184)])]
    height = 70 + sum(size[1]+45 for _, targets in cases for size in targets)
    full = Image.new('RGBA', (1660, height), '#d7c5ae')
    d = ImageDraw.Draw(full)
    label(d, (20, 10), '9-SLICE QA - fixed 48px corners; source pixels, no whole-image stretching')
    y = 50
    for name, targets in cases:
        original = images[name]
        for size in targets:
            rendered = nine_slice(original, size, SPECS[name]['border'])
            for x1, y1, x2, y2, tx, ty in [(0,0,48,48,0,0), (original.width-48,0,original.width,48,size[0]-48,0), (0,original.height-48,48,original.height,0,size[1]-48), (original.width-48,original.height-48,original.width,original.height,size[0]-48,size[1]-48)]:
                assert np.array_equal(np.array(original.crop((x1,y1,x2,y2))), np.array(rendered.crop((tx,ty,tx+48,ty+48))))
            label(d, (20, y), f'{name}: {size[0]} x {size[1]}')
            full.alpha_composite(rendered, (20,y+25))
            y += size[1]+45
    full.convert('RGB').save(QA/'QA_9Slice.png')
    metadata['verification'] = {'png_count': 4, 'alpha_edges_clear': True, 'panel_cores_opaque': True, 'nine_slice_cases': 5, 'all_four_corners_pixel_identical_in_every_case': True, 'unity_run': False}
    (ROOT/'slicing.json').write_text(json.dumps(metadata, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
    with zipfile.ZipFile(ROOT/'Reset_Assets_v1.zip','w',zipfile.ZIP_DEFLATED) as archive:
        for path in sorted(OUT.glob('*.png')):
            archive.write(path, path.name)
    print(json.dumps(metadata['verification']))


if __name__ == '__main__':
    main()
