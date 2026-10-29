"""QA only: compare original mockup crop, old asset and new asset at equal size."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont

OUT=Path(__file__).resolve().parents[1]
mockup=Image.open(OUT.parent.parent/'Settings_Connected_Account_Mockup.png').convert('RGBA')
reference=mockup.crop((65,1468,120,1525))
old=Image.open(OUT.parent/'settings_icon_damage_numbers.png').convert('RGBA')
new=Image.open(OUT/'settings_icon_damage_numbers.png').convert('RGBA')
canvas=Image.new('RGBA',(1050,440),'#f1dfca')
d=ImageDraw.Draw(canvas)
font=ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf',25)
small=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',18)
for i,(label,im)in enumerate([('Макет',reference),('Прежние мечи',old),('Новые мечи',new)]):
    x=i*350
    d.text((x+26,16),label,font=font,fill='#14213b')
    im=im.copy();im.thumbnail((52,52),Image.Resampling.LANCZOS)
    enlarged=im.resize((im.width*5,im.height*5),Image.Resampling.NEAREST)
    canvas.alpha_composite(enlarged,(x+(350-enlarged.width)//2,65+(270-enlarged.height)//2))
    canvas.alpha_composite(im,(x+(350-im.width)//2,355))
d.text((22,414),'Сверху — увеличение ×5. Внизу — размер 52 px. Макет показан фрагментом исходного изображения.',font=small,fill='#39435a')
canvas.convert('RGB').save(OUT/'QA/Swords_Comparison.png')
print('Swords comparison saved: 1050x440.')
