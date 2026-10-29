"""Non-destructive v2 asset export and alpha/9-slice verification.
New painted surfaces are ImageGen outputs; geometric refinements use existing SVG workflow.
No artwork is painted here: trim, alpha normalize, scale, protected 9-slice and QA only.
"""
from pathlib import Path
import json,hashlib,shutil
import numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter

OUT=Path(__file__).resolve().parents[1]
V1=OUT.parent
SRC=OUT/'Sources';QA=OUT/'QA'
old=json.loads((V1/'manifest.json').read_text(encoding='utf-8'))
native=json.loads((SRC/'vector_specs.json').read_text(encoding='utf-8'))
generated={
 'settings_window_panel':([816,1500],[60]*4,1),
 'settings_section_panel':([1552,540],[96]*4,2),
 'settings_header_blue':([1588,228],[64]*4,2),
 'settings_close_yellow_base':([664,176],[72]*4,2),
 'settings_icon_gear':([256,256],[0]*4,1),
 'settings_icon_damage_numbers':([256,256],[0]*4,1),
}
specs={}


def digest(p):return hashlib.sha256(p.read_bytes()).hexdigest()


def fix_text(value):
    if isinstance(value,str):
        try:return value.encode('cp1251').decode('utf-8')
        except (UnicodeEncodeError,UnicodeDecodeError):return value
    return value


def slice9(im,size,border):
    l,b,r,t=border;sw,sh=im.size;dw,dh=size
    assert min(l,b,r,t)>=0 and l+r<sw and t+b<sh
    assert l+r<=dw and t+b<=dh,(size,border)
    sx=(0,l,sw-r,sw);sy=(0,t,sh-b,sh)
    dx=(0,l,dw-r,dw);dy=(0,t,dh-b,dh)
    result=Image.new('RGBA',size)
    for y in range(3):
        for x in range(3):
            patch=im.crop((sx[x],sy[y],sx[x+1],sy[y+1]))
            wh=(dx[x+1]-dx[x],dy[y+1]-dy[y])
            if min(wh)>0:result.paste(patch.resize(wh,Image.Resampling.LANCZOS),(dx[x],dy[y]))
    return result


def normalize(im):
    p=np.array(im.convert('RGBA'));a=p[:,:,3]
    p[:,:,3]=np.where(a<8,0,np.where(a>=248,255,a)).astype('uint8')
    a=p[:,:,3]
    core=np.array(Image.fromarray((a>=128).astype('uint8')*255).filter(ImageFilter.MinFilter(9)))==255
    p[core,3]=255;p[p[:,:,3]==0,:3]=0
    return Image.fromarray(p)


def clean_generated(path):
    im=Image.open(path).convert('RGBA');p=np.array(im);a=p[:,:,3]
    # Keep the connected central object. Noise outside the panel is discarded,
    # and a 2px dilation preserves its true antialiased perimeter.
    mask=Image.fromarray((a>=32).astype('uint8')*255).copy()
    ImageDraw.floodfill(mask,(im.width//2,im.height//2),128)
    component=np.array(mask)==128
    assert component.sum()>a.size*.2,path
    keep=np.array(Image.fromarray(component.astype('uint8')*255).filter(ImageFilter.MaxFilter(5)))>0
    p[~keep,3]=0
    im=normalize(Image.fromarray(p));crop=im.getchannel('A').getbbox()
    return im.crop(crop),crop


for name,s in old['assets'].items():
    spec={k:fix_text(v)for k,v in s.items()}
    if name in native:
        spec.update(native[name]);im=normalize(Image.open(OUT/(name+'.png')));im.save(OUT/(name+'.png'))
    elif name in generated:
        size,border,mult=generated[name]
        suffix={'settings_section_panel':'_soft_source.png',
            'settings_icon_damage_numbers':'_reference_matched_source.png'}.get(name,'_source.png')
        source=SRC/(name+suffix)
        im,crop=clean_generated(source)
        if any(border):
            # Set section corner radius at the mockup scale before stretching
            # the center. This avoids oversized pill corners on short groups.
            base_height=360 if name=='settings_section_panel'else size[1]-4
            ratio=base_height/im.height
            im=im.resize((round(im.width*ratio),base_height),Image.Resampling.LANCZOS)
            im=slice9(im,(size[0]-4,size[1]-4),border)
        else:
            im.thumbnail((252,252),Image.Resampling.LANCZOS)
        im=normalize(im);guard=Image.new('RGBA',(im.width+4,im.height+4));guard.paste(im,(2,2));im=guard
        im.save(OUT/(name+'.png'))
        spec.update(size=list(im.size),border=[v+2 for v in border]if any(border)else border,
            origin='Sources/'+source.name,kind='imagegen',pixels_per_unit_multiplier=mult,
            source_sha256=digest(source),crop_source_px=list(crop),guard_px=2)
    else:
        shutil.copyfile(V1/(name+'.png'),OUT/(name+'.png'))
        spec.update(origin='../'+name+'.png',kind='reused_v1',
            pixels_per_unit_multiplier=(2 if s['kind']=='vector' else 1),
            source_sha256=digest(V1/(name+'.png')))
    spec['sha256']=digest(OUT/(name+'.png'))
    if name=='settings_icon_damage_numbers':
        spec['reference_use_px']=[52,52]
        spec['purpose']='Числа урона: компактные скрещённые мечи по фрагменту макета'
    specs[name]=spec


def at_use(name):
    s=specs[name];im=Image.open(OUT/(name+'.png')).convert('RGBA');size=tuple(s['reference_use_px'])
    if any(s['border']):
        m=s['pixels_per_unit_multiplier']
        if m!=1:im=im.resize((round(im.width/m),round(im.height/m)),Image.Resampling.LANCZOS)
        im=slice9(im,size,[round(v/m)for v in s['border']])
    else:im.thumbnail(size,Image.Resampling.LANCZOS)
    return im


audit={};font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',16)
for name,s in specs.items():
    im=Image.open(OUT/(name+'.png')).convert('RGBA');a=np.array(im)[:,:,3];bb=im.getchannel('A').getbbox()
    assert a.min()==0 and a.max()==255 and 0<bb[0]<bb[2]<im.width and 0<bb[1]<bb[3]<im.height,(name,bb)
    l,b,r,t=s['border'];assert l+r<im.width and t+b<im.height
    core=np.array(Image.fromarray((a>=128).astype('uint8')*255).filter(ImageFilter.MinFilter(9)))==255
    bad=int(((a<255)&core).sum());assert bad==0,(name,bad)
    audit[name]=dict(size=list(im.size),alpha_bbox=list(bb),transparent_pixels=int((a==0).sum()),
        opaque_pixels=int((a==255).sum()),partial_edge_pixels=int(((a>0)&(a<255)).sum()),
        translucent_core_pixels=bad,sha256=s['sha256'])

for theme,bg,fg in [('Light','#f3ece3','#16223c'),('Dark','#172235','#fff6e9')]:
    sheet=Image.new('RGBA',(1440,1650),bg);d=ImageDraw.Draw(sheet)
    d.text((20,15),'SETTINGS V2 • ALL 30 COMPONENTS • '+theme.upper(),font=font,fill=fg)
    for i,(name,s)in enumerate(specs.items()):
        x=i%4*360;y=60+i//4*195
        im=Image.open(OUT/(name+'.png')).convert('RGBA');im.thumbnail((320,140),Image.Resampling.LANCZOS)
        sheet.alpha_composite(im,(x+(360-im.width)//2,y))
        d.text((x+8,y+145),name.replace('settings_',''),font=font,fill=fg)
        d.text((x+8,y+168),str(s['size'])+'  border '+str(s['border']),font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',12),fill=fg)
    sheet.convert('RGB').save(QA/('Preview_All_'+theme+'.png'))

# Exact usage size review on both backgrounds; no overflowing large panels.
names=[n for n in specs if n not in ['settings_window_panel','settings_section_panel','settings_header_blue']]
for part,subset in enumerate([names[:14],names[14:]],1):
    heights=[max(100,at_use(n).height+12)for n in subset]
    sheet=Image.new('RGBA',(1960,65+sum(heights)),'#d8c6b2');d=ImageDraw.Draw(sheet)
    d.text((20,16),'V2 — EXACT REFERENCE USE SIZES — LIGHT / DARK',font=font,fill='#18233d');y=65
    for name,rh in zip(subset,heights):
        d.text((20,y+18),name.replace('settings_',''),font=font,fill='#18233d')
        for x,bg in [(370,'#f4eee6'),(1160,'#172235')]:
            d.rectangle((x,y,x+774,y+rh-6),fill=bg);im=at_use(name)
            sheet.alpha_composite(im,(x+(774-im.width)//2,y+(rh-6-im.height)//2))
        y+=rh
    sheet.convert('RGB').save(QA/f'Preview_Reference_Sizes_Part_{part}.png')

names=[n for n,s in specs.items()if any(s['border'])]
sheet=Image.new('RGBA',(1280,65+len(names)*190),'#243149');d=ImageDraw.Draw(sheet)
d.text((15,15),'V2 9-SLICE — narrow / wide, corners protected',font=font,fill='white')
for i,name in enumerate(names):
    s=specs[name];im=Image.open(OUT/(name+'.png')).convert('RGBA');l,b,r,t=s['border'];y=65+i*190
    # Review at reference border scale, rather than enlarging 2x export corners.
    m=s['pixels_per_unit_multiplier'];im=im.resize((round(im.width/m),round(im.height/m)),Image.Resampling.LANCZOS)
    border=[round(v/m)for v in s['border']];l,b,r,t=border
    d.text((15,y),name+' / PNG L,B,R,T '+str(s['border']),font=font,fill='white')
    height=s['reference_use_px'][1]
    widths=(650,950)if name=='settings_window_panel'else(max(l+r+12,220),850)
    for x,width in zip([20,350],widths):
        sample=slice9(im,(width,height),border)
        sample.thumbnail((850 if x==350 else 280,140),Image.Resampling.LANCZOS)
        sheet.alpha_composite(sample,(x,y+25))
sheet.convert('RGB').save(QA/'QA_9Slice.png')

name='settings_window_panel';s=specs[name];im=Image.open(OUT/(name+'.png')).convert('RGBA')
sheet=Image.new('RGBA',(1110,670),'#243149');d=ImageDraw.Draw(sheet)
d.text((18,15),'WINDOW 9-SLICE — reference / wider / taller',font=font,fill='white')
for x,size in [(20,(816,1500)),(380,(1010,1500)),(750,(816,1700))]:
    sample=slice9(im,size,s['border']);sample.thumbnail((340,595),Image.Resampling.LANCZOS)
    sheet.alpha_composite(sample,(x,65));d.text((x,40),str(size),font=font,fill='white')
sheet.convert('RGB').save(QA/'QA_Window_Stretch.png')

manifest=dict(version=2,reference_mockup='../../Settings_Connected_Account_Mockup.png',reference_size_px=[851,1848],
    border_order='Unity Left, Bottom, Right, Top; source PNG pixels',import_settings=old['import_settings'],assets=specs)
(OUT/'manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
(QA/'alpha_audit.json').write_text(json.dumps(audit,ensure_ascii=False,indent=2),encoding='utf-8')
print('PASS:',len(specs),'PNGs, opacity and guard checks, 9-slice samples exported.')
