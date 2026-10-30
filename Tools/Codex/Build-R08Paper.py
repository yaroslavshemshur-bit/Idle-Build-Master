"""Paper composition from imported Unity sprites; does not render or modify Unity."""
from pathlib import Path
import re
from PIL import Image, ImageDraw, ImageFont, ImageOps

REPO = Path(__file__).resolve().parents[2]
ART = REPO / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI'
OUT = REPO / 'Docs/Правки/Reports/Artifacts/R08'
OUT.mkdir(parents=True, exist_ok=True)
INK = '#182644'
MUTED = '#526078'
FONT = ART / 'HeroScreen/Fonts/NunitoSans-800.ttf'
BODY = ART / 'HeroScreen/Fonts/RobotoCondensed-600.ttf'

def text(im, xy, value, size=32, color=INK, bold=False, anchor='la'):
    ImageDraw.Draw(im).text(xy, value, font=ImageFont.truetype(str(FONT if bold else BODY), size), fill=color, anchor=anchor)

def sprite(im, name, box, sliced=False, contain=False):
    path = ART / name
    src = Image.open(path).convert('RGBA')
    x,y,w,h = map(round, box)
    if sliced:
        meta = Path(str(path)+'.meta').read_text(encoding='utf-8')
        m = re.search(r'spriteBorder: \{x: ([\d.]+), y: ([\d.]+), z: ([\d.]+), w: ([\d.]+)\}', meta)
        l,b,r,t = map(float,m.groups())
        # Unity's 100 PPU sprite, Canvas reference PPU=100, multiplier=.72.
        dl,db,dr,dt = [round(v/.72) for v in (l,b,r,t)]
        if dl+dr>w or dt+db>h:
            k=min(w/max(1,dl+dr), h/max(1,dt+db))
            dl,db,dr,dt=[round(v*k) for v in (dl,db,dr,dt)]
        sx=[0,round(l),src.width-round(r),src.width]
        sy=[0,round(t),src.height-round(b),src.height]
        dx=[0,dl,w-dr,w]; dy=[0,dt,h-db,h]
        dst=Image.new('RGBA',(w,h))
        for j in range(3):
            for i in range(3):
                if dx[i+1]<=dx[i] or dy[j+1]<=dy[j] or sx[i+1]<=sx[i] or sy[j+1]<=sy[j]: continue
                p=src.crop((sx[i],sy[j],sx[i+1],sy[j+1])).resize((dx[i+1]-dx[i],dy[j+1]-dy[j]),Image.Resampling.LANCZOS)
                dst.alpha_composite(p,(dx[i],dy[j]))
    elif contain:
        dst=Image.new('RGBA',(w,h)); fit=ImageOps.contain(src,(w,h),Image.Resampling.LANCZOS)
        dst.alpha_composite(fit,((w-fit.width)//2,(h-fit.height)//2))
    else: dst=src.resize((w,h),Image.Resampling.LANCZOS)
    im.alpha_composite(dst,(x,y))

def skin(im,name,box): sprite(im,'World/'+name+'.png',box,True)
def owner(im,name,box): sprite(im,'HeroScreen/Owner/'+name+'.png',box,True)

def button(im,box,label,size=32,gold=True):
    skin(im,'button_gold' if gold else 'button_disabled',box)
    x,y,w,h=box; text(im,(x+w/2,y+h/2),label,size,bold=True,anchor='mm')

def scrollbar(im,y,h):
    owner(im,'Not_selected_amount_button',(1165,y,16,h))
    owner(im,'Not_selected_amount_button',(1165,y+8,16,max(42,h*.28)))
    ImageDraw.Draw(im).rounded_rectangle((1169,y+10,1177,y+max(44,h*.28)),radius=4,fill='#82766d')

def base(h,stages=False):
    im=Image.new('RGBA',(1206,h),'#ded0c0')
    owner(im,'Bottom_Back_Simple',(0,0,1206,h))
    hh=round(h*.125)
    owner(im,'Плашка_название_нижней_панели',(36,0,591,hh))
    sprite(im,'HeroScreen/Owner/Map_Icon_nav.png',(60,hh*.12,106,hh*.76),contain=True)
    text(im,(184,hh/2),'Мир',61,'white',True,'lm')
    if stages:
        owner(im,'Not_selected_amount_button',(924,hh*.12,104,hh*.76))
        text(im,(976,hh/2),'‹',65,INK,True,'mm')
    owner(im,'Not_selected_amount_button',(1055,hh*.12,122,hh*.76))
    text(im,(1116,hh/2),'×',57,INK,True,'mm')
    text(im,(42,hh+14),'1. Зелёные поля' if stages else 'Локации',36,bold=True)
    text(im,(603,h-32),'Просмотр не меняет текущий бой',27,MUTED,anchor='mm')
    return im,hh+68

def locations(h):
    im,y=base(h)
    skin(im,'location_row',(30,y,1120,285))
    skin(im,'location_thumbnail_socket',(52,y+30,282,220))
    sprite(im,'LocationThumbnails/location_01_thumbnail.png',(65,y+43,256,194))
    text(im,(359,y+28),'1. Зелёные поля',43,bold=True)
    text(im,(359,y+92),'Бой и фарм: этап 6',34,'#135a9a',True)
    text(im,(359,y+141),'Пройдено этапов: 6 / 10',32)
    text(im,(359,y+188),'Босс ещё не побеждён',29,MUTED)
    owner(im,'Not_selected_amount_button',(359,y+237,410,18))
    owner(im,'Yellow_Button',(359,y+237,246,18))
    button(im,(855,y+177,260,77),'Этапы',34)
    text(im,(42,y+330),'В текущей версии доступна одна локация.',30,MUTED)
    return im

def stages(h,locked=False):
    im,y=base(h,True)
    text(im,(42,y+5),'Бой и фарм: этап 6  ·  Автопродвижение выключено',29,MUTED)
    # Three rows retain their readable height on both aspect ratios.
    row_y=y+(38 if h<1000 else 52); rh=96 if h<1000 else 112; gap=6 if h<1000 else 8
    for i,(n,status,color) in enumerate([(5,'Пройден','#277337'),(6,'Фарм сейчас','#155d9c'),(7,'Выбран · закрыт' if locked else 'Выбран · доступен','#3c546d')]):
        yy=row_y+i*(rh+gap)
        skin(im,'stage_row',(30,yy,1120,rh))
        if i==2:
            ImageDraw.Draw(im).rounded_rectangle((34,yy+3,1146,yy+rh-4),radius=23,outline='#218be0',width=5)
        sprite(im,'LocationThumbnails/location_01_stage_thumbnail.png',(50,yy+15,234,rh-30))
        text(im,(314,yy+rh/2),'Этап '+str(n),40,bold=True,anchor='lm')
        text(im,(650,yy+rh/2),status,31,color,True,'lm')
        text(im,(1102,yy+rh/2),'›',51,MUTED,True,'mm')
    scrollbar(im,row_y,3*rh+2*gap)
    dy=row_y+3*(rh+gap)+10
    dh=190 if h<1000 else 275
    skin(im,'panel_cream',(30,dy,1120,dh))
    text(im,(55,dy+12),'Выбран этап 7',34,bold=True)
    text(im,(56,dy+62),'Противники',29,bold=True)
    text(im,(618,dy+62),'Известные находки',29,bold=True)
    for x,name,label in [(58,'portrait_guard','Страж'),(247,'portrait_archer','Лучник')]:
        sz=72 if h<1000 else 120
        skin(im,'item_socket',(x,dy+99,sz,sz))
        sprite(im,'EnemyPortraits/'+name+'.png',(x+6,dy+105,sz-12,sz-12),contain=True)
        text(im,(x+sz+12,dy+sz/2+99),label,25,anchor='lm') if h<1000 else text(im,(x+sz/2,dy+sz+103),label,27,anchor='ma')
    skin(im,'divider_vertical',(578,dy+65,3,dh-85))
    text(im,(620,dy+112),'Особые находки',29,MUTED)
    text(im,(620,dy+150),'ещё неизвестны',29,MUTED)
    by=dy+dh+12
    button(im,(50,by,1080,78),'Закрыто: сначала пройдите этап 6' if locked else 'Фармить здесь',34,not locked)
    text(im,(603,by+94),'Начнётся новый бой; автопродвижение выключится.',26,MUTED,anchor='ma')
    return im

for h,label in [(1122,'1206x2622'),(918,'1080x1920')]:
    for name,fn in [('Locations',locations),('Stages',stages)]:
        panel=fn(h)
        # 918 reference units correspond to 821.76 physical pixels on 1080-wide Canvas.
        if label=='1080x1920': panel=panel.resize((1080,822),Image.Resampling.LANCZOS)
        panel.convert('RGB').save(OUT/f'{name}-{label}.png')

# Review sheet: exact same scale for the two paper window variants.
sheet=Image.new('RGBA',(2510,1460),'#172237')
text(sheet,(48,35),'R08 / БУМАЖНЫЙ МАКЕТ',40,'white',True)
text(sheet,(48,94),'Сборка из импортированных ассетов Unity • предложение v1 • не снимок игры',30,'#afbed2')
for x,name,title in [(42,'Locations','Локации'),(1262,'Stages','Этапы и подробности')]:
    text(sheet,(x,157),title,32,'white',True)
    sheet.alpha_composite(Image.open(OUT/f'{name}-1206x2622.png').convert('RGBA'),(x,216))
text(sheet,(48,1385),'Окно R01: 1206 × 1122 px • HUD и нижняя навигация вне этой сборки • прогресс условный',29,'#afbed2')
sheet.convert('RGB').save(OUT/'R08-paper-v1.png')

# Compare the lower working window only, at equal widths and natural aspect ratios.
for name,title,filename,bottom in [
    ('Locations','ЛОКАЦИИ','World_Locations_v1.png',1664),
    ('Stages','ЭТАПЫ','World_Stages_3Rows_v1.png',1698),
]:
    source=Image.open(REPO/'MAterials/UI Screens/World/Mockups'/filename).convert('RGBA')
    original=source.crop((0,876,source.width,bottom))
    paper=Image.open(OUT/f'{name}-1206x2622.png').convert('RGBA')
    width=1100
    original=original.resize((width,round(original.height*width/original.width)),Image.Resampling.LANCZOS)
    paper=paper.resize((width,round(paper.height*width/paper.width)),Image.Resampling.LANCZOS)
    ch=max(original.height,paper.height)+255
    comparison=Image.new('RGBA',(2300,ch),'#172237')
    text(comparison,(36,24),'R08 / '+title+' / СРАВНЕНИЕ',38,'white',True)
    text(comparison,(36,87),'Исходный макет',32,'white',True)
    text(comparison,(1164,87),'Бумажная сборка из ассетов Unity',32,'white',True)
    comparison.alpha_composite(original,(36,145))
    comparison.alpha_composite(paper,(1164,145))
    text(comparison,(36,ch-76),'Одинаковая ширина; пропорции сохранены. Показано только нижнее окно.',29,'#afbed2')
    text(comparison,(36,ch-39),'Справа — предложение с шапкой R01; это не рендер Unity.',28,'#afbed2')
    comparison.convert('RGB').save(OUT/f'Compare-{name}-v1.png')
print(OUT)
