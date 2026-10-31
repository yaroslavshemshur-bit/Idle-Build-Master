"""Read-only sprite audit: enlarged crops and hashes, no asset repair."""
from pathlib import Path
import hashlib
from PIL import Image, ImageDraw, ImageFont

ROOT=Path(__file__).resolve().parents[2]
ART=ROOT/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI'
SOURCE=ROOT/'MAterials/UI Screens/World/Elements_v1'
OUT=ROOT/'Docs/Правки/Reports/Artifacts/R08'
font=ImageFont.truetype(str(ART/'HeroScreen/Fonts/RobotoCondensed-600.ttf'),27)
files=['World/location_row.png','World/panel_cream.png','World/location_thumbnail_socket.png',
       'World/stage_row.png','World/button_gold.png',
       'HeroScreen/Owner/Плашка_название_нижней_панели.png']
sheet=Image.new('RGB',(1560,1300),'#172237')
draw=ImageDraw.Draw(sheet)
draw.text((26,16),'R08 / КРАЯ СПРАЙТОВ / ИСХОДНЫЕ ПИКСЕЛИ ×4',font=font,fill='white')
draw.text((26,57),'Слева: верхний край. Справа: правый край. Масштаб nearest, без 9-slice.',font=font,fill='#bfcbde')
rows=[]
for index,name in enumerate(files):
    image=Image.open(ART/name).convert('RGBA')
    y=110+index*190
    draw.text((26,y),name,font=font,fill='white')
    crops=[image.crop((max(0,image.width//2-86),0,min(image.width,image.width//2+86),24)),
           image.crop((image.width-24,max(0,image.height//2-20),image.width,min(image.height,image.height//2+20)))]
    for col,crop in enumerate(crops):
        crop=crop.resize((crop.width*4,crop.height*4),Image.Resampling.NEAREST)
        bg=Image.new('RGBA',crop.size,'#e64dc5')
        bg.alpha_composite(crop)
        sheet.paste(bg.convert('RGB'),(26+col*900,y+43))
    if name.startswith('World/'):
        src=SOURCE/Path(name).name
        same=hashlib.sha256(src.read_bytes()).digest()==hashlib.sha256((ART/name).read_bytes()).digest()
        rows.append(f'{name}: source/import SHA-256 identical = {same}')
sheet.save(OUT/'Sprite-edges-audit.png')
all_equal=all(hashlib.sha256(p.read_bytes()).digest()==hashlib.sha256((ART/'World'/p.name).read_bytes()).digest()
              for p in SOURCE.glob('*.png') if p.name!='Preview.png')
print('\n'.join(rows))
print('All 12 source/import sprite hashes identical:',all_equal)
