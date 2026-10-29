"""Coordinate-based paper proof. Composes delivered PNGs; never redraws artwork.
Text and primitive separators are QA-only layers, analogous to TMP and Unity Image.
"""
from pathlib import Path
import hashlib
import json
from PIL import Image, ImageDraw, ImageFont

HERE=Path(__file__).resolve().parent
ASSETS=HERE.parents[1]
REPO=ASSETS.parents[4]
MANIFEST=json.loads((ASSETS/'manifest.json').read_text(encoding='utf-8'))
FONT_ROOT=REPO/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/HeroScreen'
FONT=FONT_ROOT/'Fonts/NunitoSans-800.ttf'
BODY_FONT=FONT_ROOT/'Fonts/RobotoCondensed-600.ttf'
REFERENCE=ASSETS.parent.parent/'Settings_Connected_Account_Mockup.png'
W,H=851,1848
IMAGES={n:Image.open(ASSETS/(n+'.png')).convert('RGBA')for n in MANIFEST['assets']}
canvas=Image.new('RGBA',(W,H),'#f3ede3')
instances=[]
texts=[]
primitives=[]


def nine_slice(im,target,border):
    l,b,r,t=border;sw,sh=im.size;dw,dh=target
    assert dw>=l+r and dh>=t+b
    sx=(0,l,sw-r,sw);sy=(0,t,sh-b,sh)
    dx=(0,l,dw-r,dw);dy=(0,t,dh-b,dh)
    result=Image.new('RGBA',target)
    for j in range(3):
        for i in range(3):
            patch=im.crop((sx[i],sy[j],sx[i+1],sy[j+1]))
            size=dx[i+1]-dx[i],dy[j+1]-dy[j]
            if min(size)>0:
                result.paste(patch.resize(size,Image.Resampling.LANCZOS),(dx[i],dy[j]))
    return result


def place(name,x,y,w=None,h=None):
    key='settings_'+name;s=MANIFEST['assets'][key]
    box=tuple((w,h)if w is not None else s['reference_use_px'])
    im=IMAGES[key].copy()
    if any(s['border']):
        factor=1/s['pixels_per_unit_multiplier']
        if factor!=1:
            im=im.resize((round(im.width*factor),round(im.height*factor)),Image.Resampling.LANCZOS)
        im=nine_slice(im,box,[round(v*factor)for v in s['border']])
        offset=(0,0)
    else:
        im.thumbnail(box,Image.Resampling.LANCZOS)
        offset=((box[0]-im.width)//2,(box[1]-im.height)//2)
    assert 0<=x and 0<=y and x+box[0]<=W and y+box[1]<=H
    canvas.alpha_composite(im,(x+offset[0],y+offset[1]))
    instances.append(dict(asset=key+'.png',rect_xywh=[x,y,*box],render_offset=list(offset),
        image_type='Sliced'if any(s['border'])else'Simple',preserve_aspect=not any(s['border']),
        source_sha256=hashlib.sha256((ASSETS/(key+'.png')).read_bytes()).hexdigest()))


def text(value,x,y,size=32,color='#101447',center=False,stroke=0,outline='#131b43'):
    chosen=FONT if size>=37 else BODY_FONT
    font=ImageFont.truetype(str(chosen),size)
    # Text anchor y is the actual visible top, not the font ascender box.
    bbox=font.getbbox(value,stroke_width=stroke)
    width=bbox[2]-bbox[0]
    tx=x-width/2 if center else x
    layer=Image.new('RGBA',(W*2,H*2))
    hi=ImageFont.truetype(str(chosen),size*2)
    hb=hi.getbbox(value,stroke_width=stroke*2)
    ImageDraw.Draw(layer).text((round(tx*2)-hb[0],y*2-hb[1]),value,font=hi,
        fill=color,stroke_width=stroke*2,stroke_fill=outline)
    canvas.alpha_composite(layer.resize((W,H),Image.Resampling.LANCZOS))
    texts.append(dict(text=value,position=[x,y],font_size=size,font=str(chosen.relative_to(REPO)).replace('\\','/'),color=color,center=center,
        stroke=stroke,outline=outline,visible_bounds=[round(tx),y,round(tx+width),y+bbox[3]-bbox[1]]))


def line(x1,y,x2,width=5,color='#c7ae99'):
    ImageDraw.Draw(canvas).line((x1,y,x2,y),fill=color,width=width)
    primitives.append(dict(type='horizontal_separator',x1=x1,x2=x2,y=y,width=width,color=color))


# Shared canvas coordinates: top left origin, +x right, +y down, 851×1848.
place('window_panel',18,278)
for y,h in [(326,270),(610,180),(806,276),(1098,352),(1465,150)]:
    place('section_panel',38,y,776,h)
place('header_blue',30,196)
place('icon_gear',70,212)
place('close_red_base',719,212)
place('close_cross',738,228)
for name,x,y,w,h in [('icon_account',72,339,36,38),('icon_language_header',68,619,46,46),
    ('icon_music',72,817,43,46),('icon_gear',69,1107,46,46),('icon_damage_numbers',68,1471,52,52)]:
    place(name,x,y,w,h)
for y,h in [(395,184),(680,96),(878,90),(977,90),(1168,84),(1260,84),(1352,84)]:
    place('row_inset',60,y,732,h)
place('avatar_placeholder',94,424)
place('avatar_frame',87,418)
place('google_play_games_official',273,429)
place('connected_check',382,512)
place('icon_language',86,693)
place('arrow_right',746,711)
place('icon_music',87,891,58,64)
place('icon_sound',84,990,64,66)
for y,fraction in [(909,.6),(1008,.8)]:
    place('slider_track',384,y)
    place('slider_fill',388,y+3,round(300*fraction),22)
    place('slider_thumb',round(388+300*fraction)-23,y-9)
for name,y,state in [('icon_vibration',1180,'on'),('icon_screen_shake',1271,'off'),('icon_reduce_flashes',1364,'on')]:
    place(name,86,y)
    place('toggle_'+state+'_base',581,y+2)
    place('toggle_thumb',633 if state=='on'else 586,y+8)
place('segment_unselected',63,1530)
place('segment_selected',432,1530)
place('close_yellow_base',260,1670)

for x1,y,x2,label,label_x,font_size in [(320,359,784,'Аккаунт',143,40),
    (467,644,784,'Язык / Language',144,38),(251,841,784,'Звук',144,40),
    (497,1131,784,'Эффекты и отклик',144,37),(382,1499,784,'Числа урона',144,38)]:
    # Reused project font has different metrics from the flattened reference.
    # Keep a 20px gap after the actual heading instead of drawing through a glyph.
    font=ImageFont.truetype(str(FONT),font_size)
    x1=max(x1,round(label_x+font.getlength(label)+20))
    line(x1,y,x2)
line(54,1627,798,4,'#bda18a')

text('Настройки',175,224,59,'#fffefa',stroke=4)
text('Аккаунт',143,342,40)
text('Google Play Games',379,424,30)
text('Player123',380,465,32,'#5c5d79')
text('Подключено',444,524,27,'#217236')
text('Язык / Language',144,629,38)
text('Язык',185,720,32)
text('Русский',602,718,31,'#0755da')
text('Звук',144,824,40)
text('Музыка',184,911,32)
text('Звуки',185,1010,32)
text('60%',712,912,31)
text('80%',712,1011,31)
text('Эффекты и отклик',144,1117,37)
text('Вибрация',185,1199,32)
text('Тряска экрана',185,1292,32)
text('Уменьшить вспышки',185,1385,31)
text('Вкл.',699,1201,29,'#217236')
text('Выкл.',698,1294,29,'#66677e')
text('Вкл.',699,1387,29,'#217236')
text('Числа урона',144,1482,38)
text('Все',247,1553,29,center=True)
text('Меньше',612,1551,29,'#fffefa',center=True,stroke=2,outline='#2055bd')
text('Версия 0.1.0',425,1640,22,'#8d7868',center=True)
text('Закрыть',425,1696,40,'#241904',center=True)

canvas.save(HERE/'Settings_Paper_Assembly.png')
# Crop to the window in both images: identical scale, no AI reconstruction.
crop=(10,184,842,1790)
reference=Image.open(REFERENCE).convert('RGBA').crop(crop)
assembled=canvas.crop(crop)
margin=24;gap=28;heading=68;footer=48
comparison=Image.new('RGB',(2*reference.width+gap+2*margin,reference.height+heading+footer),'#e6ddd0')
d=ImageDraw.Draw(comparison)
label_font=ImageFont.truetype(str(FONT),28)
note_font=ImageFont.truetype(str(FONT_ROOT/'InterfaceBodyFont.ttf'),18)
d.text((margin,20),'ИСХОДНЫЙ МАКЕТ',font=label_font,fill='#263048')
d.text((margin+reference.width+gap,20),'ДОРАБОТАННАЯ СБОРКА V2',font=label_font,fill='#263048')
comparison.paste(reference,(margin,heading))
comparison.paste(assembled,(margin+reference.width+gap,heading))
d.text((margin,heading+reference.height+14),
    'V2: тёплые панели, яркий заголовок, объёмные кнопки, согласованные контуры. Справа — реальная сборка из PNG.',
    font=note_font,fill='#384054')
comparison.save(HERE/'Settings_Mockup_vs_Assembly.png')

before=Image.open(ASSETS.parent/'QA/PaperProof/Settings_Paper_Assembly.png').convert('RGBA').crop(crop)
before_after=comparison.copy();d=ImageDraw.Draw(before_after)
d.rectangle((0,0,before_after.width,heading),fill='#e6ddd0')
d.text((margin,20),'ПЕРВАЯ СБОРКА V1',font=label_font,fill='#263048')
d.text((margin+reference.width+gap,20),'ДОРАБОТАННАЯ СБОРКА V2',font=label_font,fill='#263048')
before_after.paste(before,(margin,heading))
before_after.save(HERE/'Settings_Before_vs_After.png')

(HERE/'coordinates.json').write_text(json.dumps(dict(canvas_px=[W,H],origin='top-left',
    comparison_crop_xyxy=list(crop),header_font=str(FONT.relative_to(REPO)).replace('\\','/'),body_font=str(BODY_FONT.relative_to(REPO)).replace('\\','/'),
    images=instances,text=texts,primitives=primitives),ensure_ascii=False,indent=2),encoding='utf-8')
assert len(instances)>40
for t in texts:
    x1,y1,x2,y2=t['visible_bounds'];assert 0<=x1<x2<=W and 0<=y1<y2<=H,t
print(f'Built paper proof: {len(instances)} PNG instances, {len(texts)} text layers, {len(primitives)} Unity-style primitive separators.')
print('Comparison:',comparison.size,'Assembly:',canvas.size)
