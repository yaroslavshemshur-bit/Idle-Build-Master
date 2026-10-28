from pathlib import Path
import hashlib, json
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[1]
assets = root / 'Sliced_v1'
manifest = json.loads((assets/'slicing.json').read_text(encoding='utf-8'))
assert hashlib.sha256((root/manifest['source']).read_bytes()).hexdigest() == manifest['source_sha256']
files = list(assets.glob('equipment_*.png'))
assert len(files) == 36
for path in files:
    im = Image.open(path)
    assert im.mode == 'RGBA' and im.getextrema()[3] == (0,255), path.name

def sliced(im, target, border):
    width,height=im.size; tw,th=target
    sx=[0,border,width-border,width]; sy=[0,border,height-border,height]
    dx=[0,border,tw-border,tw]; dy=[0,border,th-border,th]
    out=Image.new('RGBA',target)
    for y in range(3):
        for x in range(3):
            part=im.crop((sx[x],sy[y],sx[x+1],sy[y+1]))
            part=part.resize((dx[x+1]-dx[x],dy[y+1]-dy[y]),Image.Resampling.BILINEAR)
            out.alpha_composite(part,(dx[x],dy[y]))
    return out

sheet=Image.new('RGBA',(1300,1130),(32,38,48,255)); draw=ImageDraw.Draw(sheet)
for row,rarity in enumerate(('common','rare','godlike')):
    for col,(size,bg) in enumerate((((360,330),'#f7f0e5'),((360,330),'#151d30'),((450,330),'#758b9a'))):
        x=col*420+10; y=row*375+28
        panel=Image.new('RGBA',size,bg)
        panel.alpha_composite(sliced(Image.open(assets/f'equipment_card_{rarity}.png'),size,18))
        for kind,box in [('header',(12,12,size[0]-24,44)),('stats_back',(12,141,size[0]-24,100)),('special_back',(12,257,size[0]-24,58))]:
            px,py,pw,ph=box
            panel.alpha_composite(sliced(Image.open(assets/f'equipment_{kind}_{rarity}.png'),(pw,ph),12),(px,py))
        sheet.alpha_composite(panel,(x,y)); draw.text((x,y-18),f'{rarity} / {size} / {bg}',fill='white')
sheet.save(assets/'QA_9Slice.png')
print('PASS: source unchanged; 36 RGBA sprites; alpha 0..255; 9-slice proof on light/dark backgrounds.')
