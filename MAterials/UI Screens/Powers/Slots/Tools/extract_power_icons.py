"""Mechanically crop three test icons from the owner's original flattened sheet."""
from pathlib import Path
import hashlib
import json
from PIL import Image, ImageDraw

root=Path(__file__).resolve().parents[1]
source=root/'1-3 tires.png'
out=root/'Preview_Icons'
out.mkdir(exist_ok=True)
image=Image.open(source).convert('RGBA')
boxes={'whirlwind':(32,30,188,183),'vigor':(32,245,188,400),'blades':(32,463,188,619)}
records=[]
for name,box in boxes.items():
    icon=image.crop(box)
    mask=Image.new('L',(icon.width*4,icon.height*4))
    ImageDraw.Draw(mask).rounded_rectangle((0,0,mask.width-1,mask.height-1),radius=12*4,fill=255)
    icon.putalpha(mask.resize(icon.size,Image.Resampling.LANCZOS))
    file=f'power_preview_{name}.png'
    icon.save(out/file)
    records.append(dict(file=file,source_box=box,size=icon.size))
(out/'slicing.json').write_text(json.dumps(dict(source=source.name,source_sha256=hashlib.sha256(source.read_bytes()).hexdigest(),
    note='Opaque artwork/backing together, excluding rarity frame. Test presentation assets, not authored gameplay IDs.',icons=records),indent=2),encoding='utf-8')
print('Three original-pixel preview icons exported.')
