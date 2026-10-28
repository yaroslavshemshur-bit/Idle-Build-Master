"""Deterministic separation of the owner's flattened equipment sheet.

Original pixels are used for each visible object. Only the hidden card background
is estimated from unobstructed pixels; the original image is never overwritten.
"""
from pathlib import Path
import json
import hashlib
from zipfile import ZipFile, ZIP_DEFLATED
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / '6 equipment slots.png'
OUT = ROOT / 'Sliced_v1'
PARTS = ('header', 'icon_back', 'rarity', 'stats_back', 'special_back')
RARITIES = ('common', 'uncommon', 'rare', 'epic', 'legendary', 'godlike')
# Bounding boxes include a small background margin to preserve antialiasing.
COLUMNS = (
    ((17,10,295,49),(26,57,132,148),(152,92,286,135),
     (20,154,291,240),(19,246,292,299)),
    ((322,10,589,49),(329,57,432,148),(452,92,582,135),
     (325,154,586,240),(325,246,587,299)),
    ((616,10,896,49),(626,57,732,148),(751,92,888,135),
     (619,154,893,240),(619,246,894,299)),
    ((17,323,295,362),(26,371,132,461),(152,402,286,446),
     (20,469,291,553),(19,560,292,613)),
    ((322,323,589,362),(329,371,432,461),(452,402,582,446),
     (325,469,586,553),(325,560,587,613)),
    ((616,323,896,362),(626,371,732,461),(751,402,888,446),
     (619,469,893,553),(619,560,894,613)),
)


def terms(x, y, degree=2):
    return np.stack([x**i * y**j for i in range(degree+1)
                     for j in range(degree+1-i)], axis=-1)


def surface(rgb, allowed, degree=2):
    h, w = allowed.shape
    y, x = np.mgrid[-1:1:complex(h), -1:1:complex(w)]
    design = terms(x, y, degree)
    weights = np.linalg.lstsq(design[allowed], rgb[allowed], rcond=None)[0]
    result = design @ weights
    error = np.sqrt(np.mean((result[allowed] - rgb[allowed])**2))
    return result, float(error)


def morph(mask, radius, grow=False):
    filter_type = ImageFilter.MaxFilter if grow else ImageFilter.MinFilter
    return np.array(Image.fromarray(np.uint8(mask)*255).filter(
        filter_type(radius*2+1))) > 0


def largest_component(mask):
    h, w = mask.shape
    visited = np.zeros_like(mask)
    best = []
    for sy, sx in zip(*np.nonzero(mask)):
        if visited[sy, sx]:
            continue
        todo = [(sy, sx)]
        visited[sy, sx] = True
        component = []
        while todo:
            y, x = todo.pop()
            component.append((y, x))
            for ny, nx in ((y-1,x),(y+1,x),(y,x-1),(y,x+1)):
                if (0 <= ny < h and 0 <= nx < w and mask[ny, nx]
                        and not visited[ny, nx]):
                    visited[ny, nx] = True
                    todo.append((ny, nx))
        if len(component) > len(best):
            best = component
    result = np.zeros_like(mask)
    for y, x in best:
        result[y, x] = True
    return result


def save_rgba(rgb, alpha, path):
    rgba = np.concatenate((np.uint8(np.clip(np.rint(rgb), 0, 255)),
                           np.uint8(np.clip(np.rint(alpha*255), 0, 255))[...,None]), -1)
    rgba[rgba[...,3] == 0, :3] = 0
    image = Image.fromarray(rgba)
    image.save(path)
    return image


def rounded_support(shape, inset, radius=10):
    h,w = shape
    y,x = np.mgrid[:h,:w]
    cx = np.clip(x,inset+radius,w-inset-radius-1)
    cy = np.clip(y,inset+radius,h-inset-radius-1)
    return (x-cx)**2 + (y-cy)**2 <= (radius+.6)**2


def separate_object(rgb, background):
    delta = rgb - background
    distance = np.linalg.norm(delta, axis=-1)
    geometry = rounded_support(distance.shape, 2, 10)
    rough = largest_component((distance > 9) & geometry)
    core = morph(rough, 4)
    if core.sum() < 50:
        raise RuntimeError('Not enough opaque source pixels')
    foreground, error = surface(rgb, core, degree=2)
    direction = foreground - background
    alpha = np.clip(np.sum(delta * direction, axis=-1) /
                    np.maximum(np.sum(direction*direction, axis=-1), 1), 0, 1)
    support = morph(largest_component((alpha > .10) & geometry), 1, grow=True) & geometry
    alpha *= support
    alpha[alpha < .02] = 0
    # Pixels safely inside the object are kept exactly as in the source.
    opaque = morph(alpha > .65, 1)
    alpha[opaque] = 1
    clean_rgb = (rgb - (1-alpha[...,None])*background) / np.maximum(alpha[...,None], .001)
    return clean_rgb, alpha, error


def font(size):
    path = Path('C:/Windows/Fonts/arial.ttf')
    return ImageFont.truetype(str(path), size) if path.exists() else ImageFont.load_default()


def checker(size, square=14):
    h, w = size[1], size[0]
    y, x = np.mgrid[:h, :w]
    value = np.where((x//square+y//square) % 2, 54, 68).astype('uint8')
    return Image.fromarray(np.dstack((value,value,value,np.full_like(value,255))))


def main():
    OUT.mkdir(exist_ok=True)
    originals = OUT / 'Cards_Original'
    originals.mkdir(exist_ok=True)
    recomposed_dir = OUT / 'Reassembled_Check'
    recomposed_dir.mkdir(exist_ok=True)
    image = Image.open(SOURCE).convert('RGBA')
    if image.size != (907, 626):
        raise RuntimeError(f'Unexpected source size: {image.size}')
    data = np.array(image)
    records = []
    previews = []
    card_bounds = ((0,0,307,312), (307,0,602,312), (602,0,907,312),
                   (0,312,307,626), (307,312,602,626), (602,312,907,626))
    for index, rarity in enumerate(RARITIES):
        region = card_bounds[index]
        x0,y0,x1,y1 = region
        region_alpha = data[y0:y1,x0:x1,3]
        ys,xs = np.nonzero(region_alpha > 8)
        # Tight crop plus one transparent pixel where the sheet permits.
        left = max(x0, x0+int(xs.min())-1)
        top = max(y0, y0+int(ys.min())-1)
        right = min(x1, x0+int(xs.max())+2)
        bottom = min(y1, y0+int(ys.max())+2)
        card_box = (left,top,right,bottom)
        raw = image.crop(card_box)
        raw.save(originals / f'equipment_complete_{rarity}.png')
        rgb = np.array(raw)[...,:3].astype(float)
        alpha = np.array(raw)[...,3]/255.
        boxes = []
        for box in COLUMNS[index]:
            boxes.append((box[0]-left-2,box[1]-top-2,
                          box[2]-left+2,box[3]-top+2))
        h,w = alpha.shape
        yy,xx = np.mgrid[:h,:w]
        # Avoid frame lighting. Fit only genuinely visible main background.
        sample = ((alpha > .99) & (xx > 17) & (xx < w-17)
                  & (yy > 14) & (yy < h-14))
        for a,b,c,d in boxes:
            sample[max(0,b-2):d+2,max(0,a-2):c+2] = False
        # Add the narrow unobstructed horizontal gaps. These constrain the
        # lower background and avoid extrapolation under the large panels.
        sample_bands = ([(51,55),(149,153),(241,243),(301,303)] if index < 3
                        else [(364,369),(463,467),(555,558),(615,617)])
        for sy,ey in sample_bands:
            band = (yy+top >= sy) & (yy+top < ey) & (xx > 20) & (xx < w-20)
            sample |= band & (alpha > .99)
        model, bg_error = surface(rgb, sample, degree=2)
        if bg_error > 4:
            raise RuntimeError(f'{rarity}: background fit error too high: {bg_error}')
        base = rgb.copy()
        interior = np.array(Image.new('L',(w,h)))
        interior_image = Image.fromarray(interior)
        ImageDraw.Draw(interior_image).rounded_rectangle((7,6,w-8,h-8),radius=10,fill=255)
        interior = np.array(interior_image) > 0
        base[interior] = model[interior]
        main_alpha = largest_component(alpha > .10)
        clean_card_alpha = alpha * morph(main_alpha, 1, grow=True)
        base_image = save_rgba(base, clean_card_alpha, OUT/f'equipment_card_{rarity}.png')
        assets = [base_image]
        reassembled = base_image.copy()
        record = dict(rarity=rarity, source_card_box=list(card_box),
                      base_file=f'equipment_card_{rarity}.png',
                      base_suggested_border_lbrt=[18,18,18,18],
                      background_reconstruction_rmse=round(bg_error,4), objects=[])
        for name, box in zip(PARTS, boxes):
            a,b,c,d = box
            clean, opacity, fit_error = separate_object(rgb[b:d,a:c],model[b:d,a:c])
            # Trim only fully transparent rows/columns; keep antialiased edges.
            ys,xs = np.nonzero(opacity > 0)
            trim = (max(0,int(xs.min())-1),max(0,int(ys.min())-1),
                    min(c-a,int(xs.max())+2),min(d-b,int(ys.max())+2))
            tl,tt,tr,tb = trim
            asset_name = f'equipment_{name}_{rarity}.png'
            asset = save_rgba(clean[tt:tb,tl:tr],opacity[tt:tb,tl:tr],OUT/asset_name)
            placement = (a+tl,b+tt)
            reassembled.alpha_composite(asset,placement)
            assets.append(asset)
            record['objects'].append(dict(file=asset_name,size=list(asset.size),
                offset_in_card=list(placement), suggested_border_lbrt=[12,12,12,12],
                foreground_fit_rmse=round(fit_error,4)))
        diff = np.array(reassembled).astype(float)-np.array(raw).astype(float)
        record['reassembly_rgb_mean_abs_error'] = round(float(np.abs(diff[...,:3]).mean()),4)
        record['reassembly_rgb_max_abs_error'] = int(np.abs(diff[...,:3]).max())
        if record['reassembly_rgb_mean_abs_error'] > 3:
            raise RuntimeError(f'{rarity}: reassembly error too high')
        reassembled.save(recomposed_dir/f'equipment_reassembled_{rarity}.png')
        previews.append(assets)
        records.append(record)
        print(f'{rarity}: background RMSE={bg_error:.3f}, reassembly MAE='
              f'{record["reassembly_rgb_mean_abs_error"]:.3f}, card={raw.size}')
    (OUT/'slicing.json').write_text(json.dumps(dict(
        source=SOURCE.name, source_size=list(image.size),
        source_sha256=hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
        note='Flattened source: hidden card backgrounds estimated; visible object pixels extracted with alpha unmatting.',
        cards=records),indent=2),encoding='utf-8')
    cell_w,cell_h = 308,344
    sheet = checker((cell_w*6,cell_h*6))
    draw = ImageDraw.Draw(sheet)
    names = ('CARD BASE','HEADER','ICON BACK','RARITY','STATS BACK','SPECIAL BACK')
    for row, assets in enumerate(previews):
        for col, asset in enumerate(assets):
            x,y = col*cell_w,row*cell_h
            draw.text((x+12,y+7),RARITIES[row].upper(),font=font(14),fill='white')
            draw.text((x+12,y+25),names[col],font=font(14),fill='white')
            display = asset.copy()
            display.thumbnail((cell_w-16,cell_h-54),Image.Resampling.LANCZOS)
            sheet.alpha_composite(display,(x+(cell_w-display.width)//2,
                                            y+48+(cell_h-54-display.height)//2))
    sheet.save(OUT/'Preview_All_Elements.png')
    rebuilt_sheet = Image.new('RGBA',image.size)
    for record in records:
        card = Image.open(recomposed_dir/f'equipment_reassembled_{record["rarity"]}.png')
        rebuilt_sheet.alpha_composite(card,tuple(record['source_card_box'][:2]))
    rebuilt_sheet.save(OUT/'Reassembled_Sheet.png')
    (OUT/'README.txt').write_text(
        '36 PNG: 6 rarities x card / header / icon_back / rarity / stats_back / special_back.\n'
        'All sprites are RGBA with transparent exterior, at native source resolution.\n'
        'Hidden card backgrounds were reconstructed from the surrounding visible color gradient.\n'
        'Visible objects were extracted from source pixels; antialiased edges were unmatted.\n'
        'Cards_Original: untouched source card crops. Reassembled_Check: verification compositions.\n'
        'slicing.json: source rectangles, object positions, suggested 9-slice borders in L/B/R/T order.\n'
        'No Unity import or gameplay changes. Original sheet is unchanged.\n',encoding='utf-8')
    package = OUT/'Equipment_Elements_36.zip'
    with ZipFile(package,'w',ZIP_DEFLATED) as archive:
        for path in sorted(OUT.glob('equipment_*.png')):
            archive.write(path,path.name)
        for name in ('slicing.json','README.txt','Preview_All_Elements.png'):
            archive.write(OUT/name,name)
    actual = list(OUT.glob('equipment_*.png'))
    assert len(actual) == 36
    for path in actual:
        exported = Image.open(path)
        assert exported.mode == 'RGBA'
        assert exported.getextrema()[3][0] == 0, path
    print(f'Exported 36 separate RGBA objects + 6 untouched card crops to {OUT}')


if __name__ == '__main__':
    main()
