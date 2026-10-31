"""Paper composition from imported Unity sprites; does not render or modify Unity."""
from pathlib import Path
import re
from PIL import Image, ImageDraw, ImageFont, ImageOps, ImageChops

REPO = Path(__file__).resolve().parents[2]
ART = REPO / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI'
OUT = REPO / 'Docs/Правки/Reports/Artifacts/R08'
OUT.mkdir(parents=True, exist_ok=True)
INK = '#182644'
MUTED = '#526078'
FONT = ART / 'HeroScreen/Fonts/NunitoSans-800.ttf'
BODY = ART / 'HeroScreen/Fonts/RobotoCondensed-600.ttf'
VERSION='v6'

def text(im, xy, value, size=32, color=INK, bold=False, anchor='la', stroke=0):
    ImageDraw.Draw(im).text(xy, value, font=ImageFont.truetype(str(FONT if bold else BODY), size), fill=color, anchor=anchor,stroke_width=stroke,stroke_fill='#15305b')

def round_mask(w,h,r):
    mask=Image.new('L',(w*4,h*4))
    ImageDraw.Draw(mask).rounded_rectangle((0,0,w*4-1,h*4-1),radius=r*4,fill=255)
    return mask.resize((w,h),Image.Resampling.LANCZOS)

def thumbnail(im,name,box,radius):
    x,y,w,h=map(round,box)
    crop=ImageOps.fit(Image.open(ART/name).convert('RGBA'),(w,h),Image.Resampling.LANCZOS)
    crop.putalpha(ImageChops.multiply(crop.getchannel('A'),round_mask(w,h,radius)))
    im.alpha_composite(crop,(x,y))

def tint(im,box,color,alpha=100,radius=20):
    x,y,w,h=map(round,box)
    layer=Image.new('RGBA',(w,h),color)
    layer.putalpha(round_mask(w,h,radius).point(lambda a:round(a*alpha/255)))
    im.alpha_composite(layer,(x,y))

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

def shade(rgb,a):
    return tuple(round(c+(255-c)*a) if a>=0 else round(c*(1+a)) for c in rgb)

def gradient_round(im,box,radius,top,bottom):
    x,y,w,h=map(round,box)
    layer=Image.new('RGBA',(w,h)); draw=ImageDraw.Draw(layer)
    for yy in range(h):
        t=yy/max(1,h-1)
        draw.line((0,yy,w,yy),fill=tuple(round(a+(b-a)*t) for a,b in zip(top,bottom)))
    layer.putalpha(round_mask(w,h,radius))
    im.alpha_composite(layer,(x,y))

def blue_surface(im,box,radius):
    # Approximate the existing UiRoundedPanel Blue palette, with its rim, lip and gloss.
    x,y,w,h=box; edge=(23,43,80); rim=(49,174,255); face=(40,107,208)
    gradient_round(im,box,radius,shade(edge,.13),edge)
    gradient_round(im,(x+4,y+4,w-8,h-8),radius-4,shade(rim,.22),shade(rim,-.36))
    gradient_round(im,(x+4,y+5,w-8,h-18),radius-4,shade(rim,.24),shade(rim,-.12))
    gradient_round(im,(x+11,y+12,w-22,h-32),max(1,radius-11),shade(face,.12),shade(face,-.16))
    tint(im,(x+13,y+12,w-26,max(6,(h-32)*.48)),'#ffffff',24,max(1,(h-32)*.14))

def navigation_symbol(im,box,kind):
    x,y,w,h=map(round,box); scale=4
    layer=Image.new('RGBA',(w*scale,h*scale)); draw=ImageDraw.Draw(layer)
    def poly(points,color): draw.polygon([(round(px*w*scale),round((1-py)*h*scale)) for px,py in points],fill=color)
    def circle(cx,cy,r,color):
        xx=cx*w*scale; yy=(1-cy)*h*scale; rr=r*w*scale
        draw.ellipse((xx-rr,yy-rr,xx+rr,yy+rr),fill=color)
    if kind=='back':
        points=[(.04,.5),(.45,.92),(.45,.70),(.96,.70),(.96,.30),(.45,.30),(.45,.08)]
        poly(points,'#15305b');poly([(.5+(px-.5)*.86,.5+(py-.5)*.86) for px,py in points],'white')
    else:
        poly([(.06,.63),(.5,.02),(.94,.63)],'#094897');circle(.5,.65,.46,'#094897')
        poly([(.14,.63),(.5,.10),(.86,.63)],'#0f91ff');circle(.5,.65,.39,'#0f91ff')
        circle(.5,.67,.20,'#48deff');circle(.5,.67,.13,'#0550b5')
    im.alpha_composite(layer.resize((w,h),Image.Resampling.LANCZOS),(x,y))

def portrait(im,name,box):
    x,y,w,h=map(round,box); layer=Image.new('RGBA',(w,h))
    source=Image.open(ART/name).convert('RGBA')
    bounds=source.getchannel('A').getbbox()
    if not bounds: raise ValueError('Empty portrait: '+name)
    l,t,r,b=bounds
    # R07 display crop: visible alpha bounds with a one-pixel guard, same source texture.
    source=source.crop((max(0,l-1),max(0,t-1),min(source.width,r+1),min(source.height,b+1)))
    art=ImageOps.contain(source,(round(w*.8),round(h*.8)),Image.Resampling.LANCZOS)
    layer.alpha_composite(art,((w-art.width)//2,(h-art.height)//2))
    layer.putalpha(ImageChops.multiply(layer.getchannel('A'),round_mask(w,h,16)))
    im.alpha_composite(layer,(x,y))

def badge(im,box,label,size=30):
    x,y,w,h=box
    gradient_round(im,box,h/2,(13,100,195),(13,100,195))
    gradient_round(im,(x+2,y+2,w-4,h-4),(h-4)/2,(20,129,249),(20,129,249))
    text(im,(x+w/2,y+h/2),label,size,'white',True,'mm',1)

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
        blue_surface(im,(924,hh*.12,104,hh*.76),18)
        navigation_symbol(im,(942,hh*.12+hh*.76*.17,68,hh*.76*.66),'back')
    sprite(im,'Settings/Owner/settings_close_red_base.png',(1065,hh*.12,104,hh*.76),contain=True)
    sprite(im,'Settings/Owner/settings_close_cross.png',(1085,hh*.27,64,hh*.46),contain=True)
    text(im,(42,hh+8),'1. Зелёные поля' if stages else 'Локации',36,bold=True)
    text(im,(603,h-27),'Просмотр не меняет текущий бой',28,MUTED,anchor='mm')
    return im,hh+52

def location_card(im,y,state='current',height=260):
    skin(im,'location_row',(30,y,1120,height))
    compact=height<240
    thumbnail(im,'LocationThumbnails/location_01_thumbnail.png',(80,y+42,250,height-84),20)
    text(im,(380,y+(36 if compact else 42)),'1. Зелёные поля',38 if compact else 42,bold=True)
    if state=='current': badge(im,(844,y+(33 if compact else 42),264,48 if compact else 61),'Сейчас здесь',27 if compact else 30)
    if state=='completed':
        sprite(im,'Settings/Owner/settings_connected_check.png',(844,y+42,40,40),contain=True)
        text(im,(894,y+46),'Босс побеждён',26,'#247436',True)
    if state=='locked':
        tint(im,(80,y+42,250,height-84),'#6c7483',140,20)
        sprite(im,'ResetScreen/Owner/reset_lock_icon.png',(148,y+height/2-46,86,92),contain=True)
        text(im,(380,y+(92 if compact else 112)),'Победите босса',29 if compact else 33,MUTED)
        text(im,(380,y+(132 if compact else 156)),'предыдущей локации',29 if compact else 33,MUTED)
        text(im,(976,y+62),'Закрыто',29,MUTED,True,'mm')
    else:
        text(im,(380,y+(88 if compact else 112)),'Пройдено этапов: '+('10' if state=='completed' else '6' if state=='current' else '0')+' / 10',30 if compact else 33)
        bh=34 if compact else 38
        owner(im,'Combat_Bar_Back',(380,y+height-44-bh,416,bh))
        if state!='available': owner(im,'Combat_HP_Fill' if state=='completed' else 'Combat_Readiness_Fill',(385,y+height-39-bh,406 if state=='completed' else 244,bh-10))
    button(im,(844,y+height-126,264,84),'Этапы',35,state!='locked')

def locations(h):
    im,y=base(h)
    rh=212 if h<1000 else 260
    for i,state in enumerate(['current','completed','locked']): location_card(im,y+i*(rh+10),state,rh)
    scrollbar(im,y,min(h-y-60,3*(rh+10)-10))
    return im

def stages(h,locked=False,known=False):
    im,y=base(h,True)
    text(im,(43,y+2),'Сейчас: этап '+('7' if known else '6'),31,bold=True)
    text(im,(1138,y+2),'Открыто: '+('8' if known else '6' if locked else '7')+' / 10',31,bold=True,anchor='ra')
    # Three rows retain their readable height on both aspect ratios.
    row_y=y+44; rh=94 if h<1000 else 126; gap=6 if h<1000 else 8
    selected=8 if known else 7
    for i,(n,status,color) in enumerate([(selected-2,'Пройден','#277337'),(selected-1,'Фарм сейчас','#155d9c'),(selected,'Закрыт' if locked else 'Доступен','#263f5e')]):
        yy=row_y+i*(rh+gap)
        skin(im,'stage_row',(30,yy,1120,rh))
        if i==1: tint(im,(37,yy+7,1106,rh-14),'#ffca50',100,20)
        if i==2:
            tint(im,(37,yy+7,1106,rh-14),'#c1c3c7' if locked else '#7bd0ff',135,20)
            ImageDraw.Draw(im).rounded_rectangle((34,yy+3,1146,yy+rh-4),radius=23,outline='#218be0',width=5)
        thumbnail(im,'LocationThumbnails/location_01_stage_thumbnail.png',(60,yy+18,252,rh-36),16)
        if i==1:
            navigation_symbol(im,(344,yy+rh/2-29,44,58),'pin')
        text(im,(407 if i==1 else 356,yy+rh/2),'Этап '+str(n),42,bold=True,anchor='lm')
        if i==0:
            sprite(im,'Settings/Owner/settings_connected_check.png',(708,yy+rh/2-24,51,48),contain=True)
            text(im,(779,yy+rh/2),status,35,color,True,'lm')
        elif i==1: badge(im,(710,yy+rh/2-31,337,62),status,32)
        else:
            if locked: sprite(im,'ResetScreen/Owner/reset_lock_icon.png',(708,yy+rh/2-27,51,54),contain=True)
            text(im,(779,yy+rh/2),status,35,color,True,'lm')
        text(im,(1102,yy+rh/2),'›',62,MUTED,True,'mm')
    scrollbar(im,row_y,3*rh+2*gap)
    dy=row_y+3*(rh+gap)+10
    dh=h-52-dy
    # The original combined asset gives the blue strip the full panel width and overlap.
    skin(im,'details_panel_with_header',(30,dy,1120,dh))
    hh=62
    text(im,(65,dy+hh/2+4),'Выбран этап '+str(selected),34,'white',True,'lm',1)
    ty=dy+hh+13; iy=ty+48; sz=84 if h<1000 else 126
    text(im,(66,ty),'Противники',32,bold=True)
    text(im,(622,ty),'Известные находки',32,bold=True)
    for x,name,label in [(120,'portrait_guard','Страж'),(343,'portrait_archer','Лучник')]:
        sprite(im,'Collections/Owner/Brown_Panel.png',(x,iy,sz,sz),sliced=True)
        portrait(im,'EnemyPortraits/'+name+'.png',(x,iy,sz,sz))
        if h<1000: text(im,(x+sz+10,iy+sz/2),label,27,anchor='lm',bold=True)
        else: text(im,(x+sz/2,iy+sz+4),label,26,anchor='ma',bold=True)
    skin(im,'divider_vertical',(578,ty+3,4,min(sz+68,dy+dh-124-(ty+3)-18)))
    if known:
        sprite(im,'Collections/Owner/Brown_Panel.png',(720,iy,sz,sz),sliced=True)
        sprite(im,'EquipmentIcons/item_hobgoblin_bulwark.png',(725,iy+5,sz-10,sz-10),contain=True)
        text(im,(720+sz/2,iy+sz+4),'Оплот хобгоблина',26,anchor='ma',bold=True)
    else:
        text(im,(625,iy+20),'Особые находки',31,MUTED)
        text(im,(625,iy+61),'ещё неизвестны',31,MUTED)
    by=dy+dh-124
    button(im,(56,by,1068,76),'Этап закрыт' if locked else 'Фармить здесь',39,not locked)
    text(im,(603,by+86),'Чтобы открыть этап, сначала пройдите этап 6.' if locked else 'Начнётся новый бой; автопродвижение выключится.',25,MUTED,anchor='ma')
    return im

for h,label in [(1122,'1206x2622'),(918,'1080x1920')]:
    for name,fn in [('Locations',locations),('Stages',stages)]:
        panel=fn(h)
        # 918 reference units correspond to 821.76 physical pixels on 1080-wide Canvas.
        if label=='1080x1920': panel=panel.resize((1080,822),Image.Resampling.LANCZOS)
        panel.convert('RGB').save(OUT/f'{name}-{label}-{VERSION}.png')
stages(1122,known=True).convert('RGB').save(OUT/f'Stages-known-find-{VERSION}.png')
stages(1122,locked=True).convert('RGB').save(OUT/f'Stages-locked-{VERSION}.png')
available=Image.new('RGBA',(1206,290),'#ded0c0')
location_card(available,8,'available',270)
available.convert('RGB').save(OUT/f'Location-available-{VERSION}.png')

# Review sheet: exact same scale for the two paper window variants.
sheet=Image.new('RGBA',(2510,1460),'#172237')
text(sheet,(48,35),'R08 / БУМАЖНЫЙ МАКЕТ',40,'white',True)
text(sheet,(48,94),'Сборка из импортированных ассетов Unity • предложение '+VERSION+' • не снимок игры',30,'#afbed2')
for x,name,title in [(42,'Locations','Локации'),(1262,'Stages','Этапы и подробности')]:
    text(sheet,(x,157),title,32,'white',True)
    sheet.alpha_composite(Image.open(OUT/f'{name}-1206x2622-{VERSION}.png').convert('RGBA'),(x,216))
text(sheet,(48,1385),'Окно R01 • слева — примеры состояний одной карточки, не игровой список • справа — просмотр этапа',29,'#afbed2')
sheet.convert('RGB').save(OUT/f'R08-paper-{VERSION}.png')

# Compare the lower working window only, at equal widths and natural aspect ratios.
for name,title,filename,bottom in [
    ('Locations','ЛОКАЦИИ','World_Locations_v1.png',1664),
    ('Stages','ЭТАПЫ','World_Stages_3Rows_v1.png',1698),
]:
    source=Image.open(REPO/'MAterials/UI Screens/World/Mockups'/filename).convert('RGBA')
    original=source.crop((0,876,source.width,bottom))
    paper=Image.open(OUT/f'{name}-1206x2622-{VERSION}.png').convert('RGBA')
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
    comparison.convert('RGB').save(OUT/f'Compare-{name}-{VERSION}.png')
print(OUT)
