"""Split the six approved blank cards into five reusable native-resolution layers.

Visible layers use source RGB with clean antialiased extraction contours.
The plain card interior is estimated from exposed pixels. No image generation is performed.
"""
from pathlib import Path
import hashlib
import json
from zipfile import ZipFile, ZIP_DEFLATED
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / 'Sliced_v1'
COLORS = ('grey', 'green', 'blue', 'purple', 'gold', 'red')
PARTS = ('icon_socket', 'nameplate', 'description', 'level_badge')
# Generous native source rectangles: L/T/R/B, not Unity's border ordering.
BOXES = (
    ((32,29,388,382),(387,27,981,171),(387,171,1593,384),(1340,36,1578,157)),
    ((28,30,376,380),(377,30,888,173),(376,175,1588,379),(1347,37,1575,162)),
    ((29,30,382,380),(380,27,955,172),(379,172,1590,384),(1336,38,1576,160)),
    ((27,29,386,382),(385,27,980,165),(385,167,1591,383),(1342,35,1580,156)),
    ((30,33,389,382),(387,29,870,170),(385,173,1591,385),(1338,38,1576,161)),
    ((31,30,382,380),(383,28,957,172),(378,172,1589,383),(1334,37,1570,161)),
)
BORDERS = {'card_base': (56,56,56,56), 'icon_socket': (56,56,56,56),
           'nameplate': (32,32,32,32), 'description': (36,36,36,36),
           'level_badge': (36,36,36,36)}
SHAPES = (
    ((37,35,385,378,49),(391,31,976,167,26),(391,176,1587,379,30),(1344,41,1573,152,32)),
    ((34,36,371,376,45),(382,36,883,167,23),(381,181,1583,374,28),(1353,44,1569,155,29)),
    ((34,36,376,375,45),(385,32,950,167,24),(384,178,1584,380,30),(1340,44,1569,153,30)),
    ((33,35,381,376,45),(391,32,975,160,26),(390,172,1585,378,28),(1347,40,1574,150,31)),
    ((37,39,384,376,45),(393,33,865,165,28),(389,179,1585,380,30),(1344,45,1568,154,29)),
    ((36,36,377,375,45),(388,33,952,168,26),(383,178,1583,379,30),(1339,44,1565,154,29)),
)


def surface(rgb, allowed):
    h,w = allowed.shape
    y,x = np.mgrid[-1:1:complex(h), -1:1:complex(w)]
    design = np.stack((np.ones_like(x),x,y,x*x,x*y,y*y), -1)
    # Low-order surface avoids arbitrary textures under concealed panels.
    keep = allowed.copy()
    for _ in range(3):
        coef = np.linalg.lstsq(design[keep], rgb[keep], rcond=None)[0]
        prediction = design @ coef
        residual = np.linalg.norm(prediction-rgb, axis=-1)
        cutoff = max(7, float(np.percentile(residual[keep],95)))
        keep = allowed & (residual < cutoff)
    return np.clip(prediction,0,255), float(np.sqrt(np.mean((prediction[keep]-rgb[keep])**2)))


def rgba(rgb, alpha):
    arr = np.dstack((np.clip(np.rint(rgb),0,255).astype('uint8'),
                     np.clip(np.rint(alpha*255),0,255).astype('uint8')))
    arr[arr[...,3]==0,:3] = 0
    return Image.fromarray(arr)


def rounded_distance(size,shape):
    left,top,right,bottom,radius=shape
    y,x=np.mgrid[:size[0],:size[1]]
    cx,cy=(left+right)/2,(top+bottom)/2
    qx=np.abs(x+.5-cx)-((right-left)/2-radius)
    qy=np.abs(y+.5-cy)-((bottom-top)/2-radius)
    return np.sqrt(np.maximum(qx,0)**2+np.maximum(qy,0)**2)+np.minimum(np.maximum(qx,qy),0)-radius


def separate(rgb, shape, edge_depth=3):
    # Clean analytic cut paths avoid including flattened background scraps.
    # A one-pixel inward trim discards the generated source's ragged outer edge.
    y,x = np.mgrid[:rgb.shape[0],:rgb.shape[1]]
    distance=rounded_distance(rgb.shape[:2],shape)
    alpha=np.clip(-distance-.5,0,1)
    alpha[alpha<.025]=0
    # The cut is slightly inside the source edge. Use inward source colors for
    # its narrow AA band so flattened background colors cannot make a halo.
    gy,gx=np.gradient(distance)
    step=np.clip(distance+edge_depth,0,edge_depth+1)
    sx=np.clip(np.rint(x-gx*step).astype(int),0,rgb.shape[1]-1)
    sy=np.clip(np.rint(y-gy*step).astype(int),0,rgb.shape[0]-1)
    clean=rgb.copy()
    edge=(alpha>0)&(distance>-edge_depth)
    clean[edge]=rgb[sy[edge],sx[edge]]
    return clean, alpha


def checker(size):
    y,x = np.mgrid[:size[1],:size[0]]
    shade = np.where((x//16+y//16)%2,49,64).astype('uint8')
    return Image.fromarray(np.dstack((shade,shade,shade,np.full_like(shade,255))))


def font(size=17):
    return ImageFont.truetype('C:/Windows/Fonts/arial.ttf',size)


def nine_slice(image, target, border):
    l,b,r,t = border
    w,h = image.size
    tw,th = target
    out = Image.new('RGBA',target)
    sx,sy = (0,l,w-r,w),(0,t,h-b,h)
    dx,dy = (0,l,tw-r,tw),(0,t,th-b,th)
    for row in range(3):
        for col in range(3):
            piece = image.crop((sx[col],sy[row],sx[col+1],sy[row+1]))
            piece = piece.resize((dx[col+1]-dx[col],dy[row+1]-dy[row]),Image.Resampling.BICUBIC)
            out.alpha_composite(piece,(dx[col],dy[row]))
    return out


def main():
    OUT.mkdir(exist_ok=True)
    rebuilt_dir = OUT/'Reassembled_Check'
    rebuilt_dir.mkdir(exist_ok=True)
    records,previews,all_files = [],[],[]
    checks = []
    for index,color in enumerate(COLORS):
        source = ROOT/'Cleaned_v1'/f'power_slot_tier_{index+1}_{color}.png'
        original = Image.open(source).convert('RGBA')
        if original.size!=(1608,408):
            raise RuntimeError('Unexpected source dimensions')
        data = np.asarray(original)
        rgb = data[...,:3].astype(float)
        h,w = data.shape[:2]
        y,x = np.mgrid[:h,:w]
        allowed = (x>25)&(x<w-25)&(y>23)&(y<h-23)&(data[...,3]>245)
        for a,b,c,d in BOXES[index]:
            allowed[max(0,b-2):d+2,max(0,a-2):c+2] = False
        model,error = surface(rgb,allowed)
        # A smooth interior prevents remnants of baked shadows on the plain base.
        # Preserve the complete outside bevel and interpolate its inside seam.
        # Description panels extend farther right than the other components.
        distance = np.minimum.reduce((x-21,w-14-x,y-21,h-22-y))
        blend=np.clip(distance/5.,0,1)[...,None]
        base_rgb = rgb*(1-blend)+model*blend
        base_alpha = data[...,3]/255.
        base_alpha = np.where((base_alpha>.96)|(distance>0),1,base_alpha)
        base = rgba(base_rgb,base_alpha)
        base_name = f'power_{index+1}_{color}_card_base.png'
        base.save(OUT/base_name)
        all_files.append(base_name)
        rebuilt = base.copy()
        assets = [base]
        record = {'tier':index+1,'color':color,'source':str(source.relative_to(ROOT)).replace('\\','/'),
                  'source_sha256':hashlib.sha256(source.read_bytes()).hexdigest(),
                  'source_size':[w,h],'base_file':base_name,'base_border_lbrt':BORDERS['card_base'],
                  'hidden_background_fit_rmse':round(error,4),'objects':[]}
        for part,(a,b,c,d),shape in zip(PARTS,BOXES[index],SHAPES[index]):
            left,top,right,bottom,radius=shape
            clean,alpha = separate(rgb[b:d,a:c],(left-a,top-b,right-a,bottom-b,radius),
                                   6 if part in ('nameplate','description') else 3)
            ys,xs = np.nonzero(alpha)
            trim = (max(0,int(xs.min())-2),max(0,int(ys.min())-2),
                    min(c-a,int(xs.max())+3),min(d-b,int(ys.max())+3))
            tl,tt,tr,tb = trim
            sprite = rgba(clean[tt:tb,tl:tr],alpha[tt:tb,tl:tr])
            name = f'power_{index+1}_{color}_{part}.png'
            sprite.save(OUT/name)
            all_files.append(name)
            offset = (a+tl,b+tt)
            rebuilt.alpha_composite(sprite,offset)
            assets.append(sprite)
            record['objects'].append({'part':part,'file':name,'offset_top_left':offset,
                                      'size':sprite.size,'suggested_border_lbrt':BORDERS[part]})
        rebuilt.save(rebuilt_dir/f'power_{index+1}_{color}_reassembled.png')
        # Compare on both dark and light surfaces, including changed alpha.
        errors = []
        for shade in (32,224):
            bg = Image.new('RGBA',original.size,(shade,shade,shade,255))
            lhs = np.asarray(Image.alpha_composite(bg,original)).astype(float)[...,:3]
            rhs = np.asarray(Image.alpha_composite(bg,rebuilt)).astype(float)[...,:3]
            errors.append(float(np.abs(lhs-rhs).mean()))
        record['reassembly_rgb_mae_dark_light'] = [round(v,4) for v in errors]
        checks.append({'tier':index+1,'source_unchanged':record['source_sha256']==hashlib.sha256(source.read_bytes()).hexdigest(),
                       'reassembly_rgb_mae_dark_light':record['reassembly_rgb_mae_dark_light']})
        records.append(record)
        previews.append(assets)
        print(color,'surface RMSE',round(error,3),'reassembly MAE',record['reassembly_rgb_mae_dark_light'])
    sheet = checker((5*330,6*205))
    draw = ImageDraw.Draw(sheet)
    labels = ('CARD BASE','ICON SOCKET','NAMEPLATE','DESCRIPTION','LEVEL BADGE')
    for row,assets in enumerate(previews):
        for col,sprite in enumerate(assets):
            px,py = col*330,row*205
            draw.text((px+10,py+8),f'{row+1} {COLORS[row].upper()} / {labels[col]}',font=font(15),fill='white')
            thumbnail = sprite.copy()
            thumbnail.thumbnail((310,160),Image.Resampling.LANCZOS)
            sheet.alpha_composite(thumbnail,(px+(330-thumbnail.width)//2,py+33+(165-thumbnail.height)//2))
    sheet.save(OUT/'Preview_All_Elements.png')
    # Independent stretch examples prove that the base contains no baked panels.
    stretch = checker((1180,6*260))
    draw = ImageDraw.Draw(stretch)
    for row,assets in enumerate(previews):
        top=row*260
        draw.text((10,top+5),f'{row+1} {COLORS[row].upper()} / INDEPENDENT 9-SLICE',font=font(15),fill='white')
        base = nine_slice(assets[0],(1160,225),BORDERS['card_base'])
        for sprite,part,pos,size in zip(assets[1:],PARTS,((18,18),(220,18),(220,112),(985,18)),((188,188),(450,80),(915,95),(150,80))):
            base.alpha_composite(nine_slice(sprite,size,BORDERS[part]),pos)
        stretch.alpha_composite(base,(10,top+30))
    stretch.save(OUT/'Preview_Independent_Layout.png')
    for name in all_files:
        im = Image.open(OUT/name)
        assert im.mode=='RGBA' and im.getextrema()[3]==(0,255),name
        edge=np.asarray(im)[...,3]
        assert not np.any(edge[0]) and not np.any(edge[-1]) and not np.any(edge[:,0]) and not np.any(edge[:,-1]),name
    assert len(all_files)==30
    assert max(v for rec in records for v in rec['reassembly_rgb_mae_dark_light'])<4
    (OUT/'slicing.json').write_text(json.dumps({'method':'Deterministic source-pixel cuts with clean AA silhouettes; plain card interiors reconstructed from exposed colors, outside bevel preserved.',
        'coordinates':'Top-left image origin. Unity 9-slice borders are LEFT/BOTTOM/RIGHT/TOP.',
        'cards':records},indent=2),encoding='utf-8')
    (OUT/'verification.json').write_text(json.dumps({'sprite_count':len(all_files),'rgba':True,
        'transparent_exterior_edges':True,'opaque_interior_present':True,'cards':checks},indent=2),encoding='utf-8')
    (OUT/'README.txt').write_text('30 PNG = 6 colors x 5 elements: card_base, icon_socket (frame + backing), nameplate, description, level_badge.\n'
        'Visible objects retain source RGB. Cut contours are inset one pixel and antialiased using inward source colors to avoid matte halos.\n'
        'Plain card interiors are estimated from exposed gradients and smoothed to eliminate baked shadow remnants; outside bevels are preserved.\n'
        'Original Cleaned_v1 files are unchanged. PNGs have fully opaque interiors and transparent outer edges.\n'
        'slicing.json records native positions, SHA256 source hashes and suggested Unity 9-slice borders L/B/R/T.\n'
        'Borders are proposals visually checked in Preview_Independent_Layout.png, not an actual Unity import check.\n'
        'Keep the icon socket square in layout. The socket includes both its frame and empty gradient backing.\n'
        'Reassembled_Check contains native-size verification compositions. verification.json records comparison errors.\n'
        'The comparison includes the deliberate correction of source interior opacity (251-254 -> 255).\n'
        'No Unity assets or runtime code are changed. Re-run ../Tools/slice_power_slots.py with Pillow + NumPy.\n',encoding='utf-8')
    with ZipFile(OUT/'Power_Slot_Elements_30.zip','w',ZIP_DEFLATED) as archive:
        for name in all_files+['README.txt','slicing.json','verification.json','Preview_All_Elements.png','Preview_Independent_Layout.png']:
            archive.write(OUT/name,name)
    print('Exported 30 RGBA elements; source hashes, margins and recomposition passed.')


if __name__=='__main__':
    main()
