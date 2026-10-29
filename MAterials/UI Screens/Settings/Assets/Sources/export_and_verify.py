"""Export existing / generated artwork and verify the asset-only delivery.

No artwork is painted by this script. Operations: alpha cleanup, transparent
trim/guard, proportional resampling, 9-slice assembly and QA contact sheets.
Run after node Sources/build_controls.cjs with the bundled Python (Pillow/NumPy).
"""
from pathlib import Path
import hashlib
import json
import shutil
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = Path(__file__).resolve().parents[1]
REPO = OUT.parents[3]
SRC = OUT / 'Sources'
QA = OUT / 'QA'
MATERIALS = REPO / 'MAterials/UI Screens/Main Screen Elements'
UNITY = 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/HeroScreen/Owner/'
SPECS = json.loads((SRC / 'vector_specs.json').read_text())


def opaque_core(im):
    pixels=np.array(im.convert('RGBA'))
    a=pixels[:,:,3]
    pixels[:,:,3]=np.where(a>=248,255,a).astype('uint8')
    return Image.fromarray(pixels)


# SVG rasterization can leave alpha 250–254 in the resampling ring inside the
# outline. Resolve only that almost-opaque ring, keeping genuine edge coverage.
for native in SPECS:
    p=OUT/(native+'.png')
    opaque_core(Image.open(p)).save(p)


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def guard(im, px=2):
    result = Image.new('RGBA', (im.width + px*2, im.height + px*2))
    result.paste(im, (px, px))
    return result


def reuse(name, original, use, border, purpose):
    path = MATERIALS / original
    im = Image.open(path).convert('RGBA')
    # Two transparent guard pixels protect existing edge coverage. Artwork unchanged.
    im = guard(im)
    im.save(OUT / (name+'.png'))
    unity = REPO / UNITY / original
    SPECS[name] = dict(size=list(im.size), reference_use_px=use,
        border=[v+2 for v in border], purpose=purpose,
        origin=str(path.relative_to(REPO)).replace('\\','/'),
        unity_original=(UNITY+original if unity.exists() else None),
        source_sha256=sha(path), kind='reused', guard_px=2)


reuse('settings_window_panel', 'Bottom_Back_Simple.png', [816,1500], [40]*4, 'Основная бежевая панель окна')
reuse('settings_section_panel', 'Bottom_Back_Section.png', [776,270], [24]*4, 'Общая подложка секций, высота задаётся layout')
reuse('settings_header_blue', 'Плашка_название_нижней_панели.png', [794,114], [24]*4, 'Синяя плашка заголовка без текста и иконки')
reuse('settings_close_yellow_base', 'Yellow_Button.png', [332,88], [18]*4, 'Жёлтая основа кнопки Закрыть без текста')
reuse('settings_segment_selected', 'Selected amount button.png', [360,62], [15]*4, 'Выбранный сегмент без текста')
reuse('settings_segment_unselected', 'Not_selected_amount_button.png', [360,62], [13]*4, 'Невыбранный сегмент без текста')
reuse('settings_icon_gear', 'Settings Icon.png', [82,82], [0]*4, 'Шестерёнка заголовка; также 46×46 для секции эффектов')
SPECS['settings_icon_gear']['border'] = [0]*4

generated_use = {
    'icon_language':[72,72], 'icon_music':[52,58], 'icon_sound':[62,62],
    'icon_vibration':[72,64], 'icon_screen_shake':[72,64],
    'icon_reduce_flashes':[68,64], 'icon_damage_numbers':[48,48],
}
purposes = {'icon_language':'Глобус языка', 'icon_music':'Музыка; повторно для заголовка секции',
 'icon_sound':'Звуки', 'icon_vibration':'Вибрация', 'icon_screen_shake':'Тряска экрана',
 'icon_reduce_flashes':'Уменьшение вспышек', 'icon_damage_numbers':'Числа урона: скрещённые мечи без цифр'}
for name, use in generated_use.items():
    source = SRC / (name+'_source.png')
    pixels = np.array(Image.open(source).convert('RGBA'))
    a = pixels[:,:,3]
    # The generator encodes opaque fills at 248–255 and tiny background noise at 1–7.
    # Preserve genuine antialias coverage between those limits, never punch color holes.
    pixels[:,:,3] = np.where(a<8,0,np.where(a>=248,255,a)).astype('uint8')
    pixels[pixels[:,:,3]==0,:3]=0
    im = Image.fromarray(pixels)
    crop = im.getchannel('A').getbbox()
    im = im.crop(crop)
    factor = 252/max(im.size)
    im = im.resize((round(im.width*factor),round(im.height*factor)),Image.Resampling.LANCZOS)
    im = opaque_core(im)
    # Resolve tiny alpha seams well inside the downsampled silhouette. A four
    # pixel erosion protects all outer edges and the intentional open gaps.
    from PIL import ImageFilter
    pixels=np.array(im)
    aa=pixels[:,:,3]
    interior=np.array(Image.fromarray((aa>=128).astype('uint8')*255).filter(ImageFilter.MinFilter(9)))==255
    pixels[interior,3]=255
    im = guard(Image.fromarray(pixels))
    export = 'settings_'+name
    im.save(OUT / (export+'.png'))
    SPECS[export] = dict(size=list(im.size),reference_use_px=use,border=[0]*4,
        purpose=purposes[name],origin='Sources/'+source.name,source_sha256=sha(source),
        crop_source_px=list(crop),kind='imagegen',guard_px=2)

# Official Google source. Trim transparent canvas only; do not recolor, redraw or
# change the silhouette. Its transparent controller cutouts are intentional.
brand_source = SRC/'games_controller_original.png'
im = Image.open(brand_source).convert('RGBA')
crop = im.getchannel('A').getbbox()
im = guard(im.crop(crop))
im.save(OUT/'settings_google_play_games_official.png')
SPECS['settings_google_play_games_official'] = dict(size=list(im.size),reference_use_px=[84,60],
    border=[0]*4,purpose='Официальный знак Google Play Games, без стилизации',
    origin='Sources/games_controller_original.png',source_sha256=sha(brand_source),
    crop_source_px=list(crop),kind='official',guard_px=2,
    download='https://developer.android.com/static/games/pgs/download-files/games-branding-icons.zip',
    archive_member='games-branding-icons/Individual_Badges_PNG/games_controller.png')


def sliced(im, target, border):
    l,b,r,t=border
    sw,sh=im.size;dw,dh=target
    assert dw>=l+r and dh>=b+t, (im.size,target,border)
    sx=(0,l,sw-r,sw);sy=(0,t,sh-b,sh)
    dx=(0,l,dw-r,dw);dy=(0,t,dh-b,dh)
    out=Image.new('RGBA',target)
    for y in range(3):
        for x in range(3):
            patch=im.crop((sx[x],sy[y],sx[x+1],sy[y+1]))
            wh=(dx[x+1]-dx[x],dy[y+1]-dy[y])
            if wh[0] and wh[1]:
                patch=patch.resize(wh,Image.Resampling.LANCZOS)
                out.paste(patch,(dx[x],dy[y]))
    return out


IMAGES={name:Image.open(OUT/(name+'.png')).convert('RGBA') for name in SPECS}
FONT=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',16)
SMALL=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',13)


def fitted(name,size):
    im=IMAGES[name].copy()
    im.thumbnail(size,Image.Resampling.LANCZOS)
    return im


def at_use(name):
    spec=SPECS[name];size=spec['reference_use_px'];im=IMAGES[name]
    if any(spec['border']):
        # Border values are source pixels. At-use rescale border thickness along
        # with the source first (2x vectors; reuse sources at their existing scale).
        scale=.5 if spec['kind']=='vector' else 1
        if scale!=1:
            im=im.resize((round(im.width*scale),round(im.height*scale)),Image.Resampling.LANCZOS)
        return sliced(im,tuple(size),[round(v*scale)for v in spec['border']])
    return fitted(name,tuple(size))


def contacts(light):
    bg='#f4eee5' if light else '#182234';fg='#14213a' if light else '#f6edde'
    names=list(SPECS);w=1440;cellw=360;cellh=190
    out=Image.new('RGBA',(w,75+((len(names)+3)//4)*cellh),bg);d=ImageDraw.Draw(out)
    d.text((22,18),'SETTINGS • ALL COMPONENTS • '+('LIGHT' if light else 'DARK'),font=FONT,fill=fg)
    for i,name in enumerate(names):
        x=(i%4)*cellw;y=65+(i//4)*cellh
        im=fitted(name,(320,125));out.alpha_composite(im,(x+(cellw-im.width)//2,y))
        d.text((x+10,y+133),name.removeprefix('settings_'),font=FONT,fill=fg)
        s=SPECS[name];d.text((x+10,y+156),f"PNG {im_size(s)} | use {s['reference_use_px']} | {s['kind']}",font=SMALL,fill=fg)
    out.convert('RGB').save(QA/('Preview_All_'+('Light' if light else 'Dark')+'.png'))


def im_size(s):
    return str(s['size'][0])+'×'+str(s['size'][1])


def reference_sheet():
    names=[n for n in SPECS if n not in ['settings_window_panel','settings_section_panel','settings_header_blue']]
    heights=[max(100,at_use(n).height+12) for n in names]
    out=Image.new('RGBA',(1960,65+sum(heights)),'#d6c5b3');d=ImageDraw.Draw(out)
    d.text((20,15),'EXACT REFERENCE USE SIZES — NO TEXT IN SPRITE FILES',font=FONT,fill='#14213a')
    y=65
    for i,name in enumerate(names):
        rh=heights[i];d.text((20,y+20),name.removeprefix('settings_'),font=FONT,fill='#14213a')
        for x,c in [(370,'#f4eee5'),(1160,'#182234')]:
            d.rectangle((x,y,x+774,y+rh-6),fill=c)
            im=at_use(name);out.alpha_composite(im,(x+(774-im.width)//2,y+(rh-6-im.height)//2))
        y+=rh
    out.convert('RGB').save(QA/'Preview_Reference_Sizes.png')
    split=65+sum(heights[:14])
    for part,(top,bottom)in enumerate([(0,split),(split,out.height)],1):
        out.crop((0,top,out.width,bottom)).convert('RGB').save(QA/f'Preview_Reference_Sizes_Part_{part}.png')


def assemble(bg):
    # Flat graphic-only assembly to check component scale and layering. No scene,
    # labels, profile text, percentages or gameplay values are written.
    out=Image.new('RGBA',(851,1848),bg)
    def place(name,xy,size=None):
        spec=SPECS[name];im=at_use(name)
        if size is not None:
            if any(spec['border']):
                scale=.5 if spec['kind']=='vector' else 1
                source=IMAGES[name]
                if scale!=1:source=source.resize((round(source.width*scale),round(source.height*scale)),Image.Resampling.LANCZOS)
                im=sliced(source,size,[round(v*scale)for v in spec['border']])
            else:im=fitted(name,size)
        out.alpha_composite(im,xy)
    place('settings_window_panel',(18,278))
    for y,h in [(326,270),(610,180),(806,276),(1098,352),(1465,150)]:
        place('settings_section_panel',(38,y),(776,h))
    place('settings_header_blue',(30,196))
    place('settings_icon_gear',(70,212))
    place('settings_close_red_base',(719,212))
    place('settings_close_cross',(738,228))
    place('settings_icon_account',(72,339))
    place('settings_icon_language_header',(68,619))
    place('settings_icon_music',(72,817),(43,46))
    place('settings_icon_gear',(69,1107),(46,46))
    place('settings_icon_damage_numbers',(70,1475))
    for y,h in [(395,184),(680,96),(878,90),(977,90),(1168,84),(1260,84),(1352,84)]:
        place('settings_row_inset',(60,y),(732,h))
    place('settings_avatar_placeholder',(94,424))
    place('settings_avatar_frame',(87,418))
    place('settings_google_play_games_official',(273,429))
    place('settings_connected_check',(382,512))
    place('settings_icon_language',(86,693))
    place('settings_arrow_right',(746,711))
    place('settings_icon_music',(90,891))
    place('settings_icon_sound',(85,993))
    for y,fraction in [(909,.6),(1008,.8)]:
        place('settings_slider_track',(384,y))
        place('settings_slider_fill',(388,y+3),(round(300*fraction),22))
        place('settings_slider_thumb',(round(388+300*fraction)-23,y-9))
    for name,y,state in [('settings_icon_vibration',1180,'on'),('settings_icon_screen_shake',1271,'off'),('settings_icon_reduce_flashes',1364,'on')]:
        place(name,(86,y))
        place('settings_toggle_'+state+'_base',(581,y+2))
        place('settings_toggle_thumb',(633 if state=='on' else 586,y+8))
    place('settings_segment_unselected',(63,1530))
    place('settings_segment_selected',(432,1530))
    place('settings_close_yellow_base',(260,1670))
    return out


def slice_sheet():
    names=[n for n,s in SPECS.items()if any(s['border'])]
    out=Image.new('RGBA',(1280,70+len(names)*190),'#243149');d=ImageDraw.Draw(out)
    d.text((20,20),'9-SLICE: NARROW / WIDE • SOURCE BORDER PIXELS = L,B,R,T',font=FONT,fill='white')
    for i,name in enumerate(names):
        s=SPECS[name];im=IMAGES[name];l,b,r,t=s['border'];y=65+i*190
        d.text((15,y),name+' '+str(s['border']),font=FONT,fill='white')
        h=max(t+b+12,min(im.height,130));narrow=max(l+r+12,180);wide=max(l+r+80,850)
        for x,w in [(20,narrow),(350,wide)]:
            result=sliced(im,(w,h),s['border']);out.alpha_composite(result,(x,y+25))
    out.convert('RGB').save(QA/'QA_9Slice.png')
    out.crop((0,245,1280,635)).convert('RGB').save(QA/'QA_9Slice_Corner_Details.png')


def audit():
    results={}
    for name,im in IMAGES.items():
        a=np.array(im)[:,:,3];bbox=im.getchannel('A').getbbox();s=SPECS[name]
        l,b,r,t=s['border']
        assert im.mode=='RGBA' and a.min()==0 and a.max()==255,name
        assert bbox and 0<bbox[0] and 0<bbox[1] and bbox[2]<im.width and bbox[3]<im.height,(name,bbox,im.size)
        assert l+r<im.width and t+b<im.height,(name,s['border'])
        # Opaque erosion core excludes antialiased boundary and intentional holes.
        from PIL import ImageFilter
        core=np.array(Image.fromarray((a>=128).astype('uint8')*255).filter(ImageFilter.MinFilter(9)))==255
        bad=int(((a<255)&core).sum())
        assert bad==0,(name,'translucent interior',bad)
        results[name]=dict(size=list(im.size),alpha_bbox=list(bbox),opaque_pixels=int((a==255).sum()),
            transparent_pixels=int((a==0).sum()),partial_edge_pixels=int(((a>0)&(a<255)).sum()),
            translucent_core_pixels=bad,sha256=sha(OUT/(name+'.png')))
        s['sha256']=results[name]['sha256']
    (QA/'alpha_audit.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')


contacts(True);contacts(False);reference_sheet();slice_sheet()
for theme,bg in [('Light','#f4eee5'),('Dark','#182234')]:
    assemble(bg).convert('RGB').save(QA/('Preview_Assembly_'+theme+'.png'))
audit()
manifest=dict(reference_mockup='../Settings_Connected_Account_Mockup.png',reference_size_px=[851,1848],
    border_order='Unity Left, Bottom, Right, Top, in source sprite pixels',
    import_settings=dict(texture_type='Sprite (2D and UI)',sprite_mode='Single',mesh_type='Full Rect',
        pixels_per_unit=100,alpha_is_transparency=True,srgb=True,compression='None',mipmaps=False,
        filter='Bilinear',wrap='Clamp',max_texture_size=2048),
    assets=SPECS)
(OUT/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
print(f'Exported / checked {len(SPECS)} separate transparent PNG sprites; QA and manifest saved.')
