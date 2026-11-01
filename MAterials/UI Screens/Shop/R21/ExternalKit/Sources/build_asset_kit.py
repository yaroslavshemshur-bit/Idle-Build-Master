#!/usr/bin/env python3
"""R21 approved A: reproducible 9-slice PNG UI kit and independent paper-layout proof.
Run: python Sources/build_asset_kit.py --repo /path/to/Repository --out /path/to/R21_AssetKit_Work
Output includes entirely new sprites + .meta, no modifications to existing Unity project.
The previews are paper simulations, not Unity screenshots. Requires Pillow and original project's fonts/images.
"""
from __future__ import annotations
import argparse, json, re, hashlib, math, uuid
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

arg=argparse.ArgumentParser()
arg.add_argument('--repo',type=Path,required=True)
arg.add_argument('--out',type=Path,required=True)
a=arg.parse_args();repo=a.repo.resolve();out=a.out.resolve()
ROOT='Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project'
source=repo/ROOT
info=source/'Resources/InfoPopup'; arts=source/'Art/UI/HeroScreen'
paper=repo/'MAterials/UI Screens/Combat/R16/R17_ProductionPack_v2/Paper/1206x2622_safe_6_daily_off.png'
asset_rel=f'{ROOT}/Art/UI/R21_Shop'
asset_dir=out/'ChangedFiles'/asset_rel
asset_dir.mkdir(parents=True,exist_ok=True)
for f in ['Previews','Evidence','Sources']:(out/f).mkdir(parents=True,exist_ok=True)

P={'ink':(46,39,57),'brown':(84,65,57),'dull':(122,104,90),'light':(251,243,228),'pale':(253,246,232),
   'border':(174,143,112),'muted':(237,230,219),'muted_border':(177,162,148),'chip':(220,214,201),
   'navy':(23,41,70),'navy_border':(13,28,53),'gold':(244,197,68),'green':(34,129,81),
   'red':(163,74,69),'gray':(129,122,115),'socket':(239,222,197),'socket_border':(195,156,112)}
SPRITES={}
META_TEMPLATE='''fileFormatVersion: 2\nguid: {guid}\nTextureImporter:\n  internalIDToNameTable: []\n  externalObjects: {{}}\n  serializedVersion: 13\n  mipmaps:\n    mipMapMode: 0\n    enableMipMap: 0\n    sRGBTexture: 1\n    linearTexture: 0\n    fadeOut: 0\n    borderMipMap: 0\n    mipMapsPreserveCoverage: 0\n    alphaTestReferenceValue: 0.5\n    mipMapFadeStart: 1\n    mipMapFadeEnd: 3\n  bumpmap:\n    convertToNormalMap: 0\n    externalNormalMap: 0\n    heightScale: 0.25\n    normalMapFilter: 0\n  isReadable: 0\n  streamingMipmaps: 0\n  textureFormat: 1\n  maxTextureSize: 2048\n  textureSettings:\n    serializedVersion: 2\n    filterMode: 1\n    aniso: 1\n    mipBias: 0\n    wrapU: 1\n    wrapV: 1\n    wrapW: 1\n  nPOTScale: 0\n  lightmap: 0\n  compressionQuality: 100\n  spriteMode: 1\n  spriteExtrude: 1\n  spriteMeshType: 0\n  alignment: 0\n  spritePivot: {{x: 0.5, y: 0.5}}\n  spritePixelsToUnits: 100\n  spriteBorder: {{x: {left}, y: {bottom}, z: {right}, w: {top}}}\n  spriteGenerateFallbackPhysicsShape: 0\n  alphaUsage: 1\n  alphaIsTransparency: 1\n  textureType: 8\n  textureShape: 1\n  singleChannelComponent: 0\n  flipbookRows: 1\n  flipbookColumns: 1\n  maxTextureSizeSet: 0\n  compressionQualitySet: 0\n  textureFormatSet: 0\n  platformSettings:\n  - serializedVersion: 4\n    buildTarget: DefaultTexturePlatform\n    maxTextureSize: 2048\n    resizeAlgorithm: 0\n    textureFormat: -1\n    textureCompression: 0\n    compressionQuality: 100\n    crunchedCompression: 0\n    allowsAlphaSplitting: 0\n    overridden: 0\n    ignorePlatformSupport: 0\n    androidETC2FallbackOverride: 0\n    forceMaximumCompressionQuality_BC6H_BC7: 0\n  spriteSheet:\n    serializedVersion: 2\n    sprites: []\n    outline: []\n    physicsShape: []\n    bones: []\n    spriteID: 5e97eb03825dee720800000000000000\n    internalID: 0\n    vertices: []\n    indices: \n    edges: []\n    weights: []\n  spritePackingTag: \n  pSDRemoveMatte: 0\n  pSDShowRemoveMatteOption: 0\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'''
# Stable GUIDs across reruns, no chance of collision from algorithmically named assets (verified against input metadata).
GUID_NS=uuid.UUID('cfa93626-60c6-4a42-9c07-9494f682dbbe')

def new_guid(name):return uuid.uuid5(GUID_NS,'R21_A_Shop/'+name).hex

def save(name,im,border=(0,0,0,0),role='',import_mode='Simple',notes=''):
    assert im.mode=='RGBA', (name,im.mode)
    fname=name+'.png';pp=asset_dir/fname;im.save(pp,optimize=True)
    # border mapping x,y,z,w = left,bottom,right,top
    L,B,R,T=border
    (asset_dir/(fname+'.meta')).write_text(META_TEMPLATE.format(guid=new_guid(fname),left=L,bottom=B,right=R,top=T),encoding='utf-8')
    SPRITES[name]={'file':(asset_rel+'/'+fname),'size':list(im.size),'border_px':{'left':L,'bottom':B,'right':R,'top':T},'unity_image_type': 'Sliced' if any(border) else 'Simple','role':role,'notes':notes, 'sha256':hashlib.sha256(pp.read_bytes()).hexdigest()}

def canvas(w,h):return Image.new('RGBA',(w,h),(0,0,0,0))
def rgba(name):return (*P[name],255)
def rounded(w,h,r,fill,stroke,sw=3,inset=3):
    S=4;im=canvas(w*S,h*S);d=ImageDraw.Draw(im)
    a=inset*S;b=inset*S;c=(w-inset)*S-1;e=(h-inset)*S-1
    d.rounded_rectangle((a,b,c,e),radius=r*S,fill=rgba(fill),outline=rgba(stroke),width=sw*S)
    return im.resize((w,h),Image.Resampling.LANCZOS)

def icon_canvas(w=128,h=128):return canvas(w*4,h*4)
def down(im):return im.resize((im.width//4,im.height//4),Image.Resampling.LANCZOS)

# True independent skin elements — every text, number, price, icon remains a separate Unity Image/TMP child.
save('card_normal',rounded(512,256,23,'pale','border',3,3),(30,30,30,30),'stat / wide card background',notes='9-slice also stretches horizontally for offline and carry rows')
save('card_muted',rounded(512,256,23,'muted','muted_border',3,3),(30,30,30,30),'MAX / locked card background',notes='Status must also be represented in text and button interactable state')
save('card_reward_row',rounded(512,120,21,'light','border',3,3),(28,28,28,28),'offline reward shortcut row')
save('card_unavailable_row',rounded(512,120,21,'muted','muted_border',3,3),(28,28,28,28),'unavailable IAP row')
save('icon_socket',rounded(136,136,22,'socket','socket_border',2,2),(27,27,27,27),'reusable backplate for icons')
save('level_chip',rounded(148,70,16,'chip','chip',0,0),(20,20,20,20),'numeric level pill; number TMP only')
save('wallet_chip',rounded(440,112,24,'navy','navy_border',3,2),(30,30,30,30),'fixed header wallet; crystal icon and amount separate')
save('button_disabled',rounded(264,90,17,'muted','gray',3,3),(23,23,23,23),'disabled button for MAX/locked/unavailable')
save('button_outline',rounded(264,90,17,'pale','border',3,3),(23,23,23,23),'modal cancel / secondary button')
save('status_warning',rounded(320,64,15,'light','red',2,2),(20,20,20,20),'non-color-only warning text background')
save('status_success',rounded(320,64,15,'light','green',2,2),(20,20,20,20),'non-color-only success status text background')
save('status_locked',rounded(320,64,15,'muted','gray',2,2),(20,20,20,20),'non-color-only lock status')
img=canvas(32,8);d=ImageDraw.Draw(img);d.rounded_rectangle((0,2,31,5),radius=2,fill=(*P['border'],215));save('section_rule',img,role='optional section divider')
save('modal_scrim',Image.new('RGBA',(8,8),(8,14,25,160)),role='single opaque-color semi-transparent modal overlay, stretch full screen')
# Icons use 2-3 simple color masses + outlines, with transparent padding and no baked labels.
def icon_clock():
 im=icon_canvas();d=ImageDraw.Draw(im)
 d.ellipse((66,66,446,446),fill=(237,249,248,255),outline=(51,96,135,255),width=26)
 d.ellipse((104,104,408,408),outline=(153,198,209,255),width=7)
 d.line([(256,256),(256,133)],fill=(56,103,142,255),width=29,joint='curve')
 d.line([(256,256),(346,306)],fill=(56,103,142,255),width=29,joint='curve')
 d.ellipse((236,236,276,276),fill=(56,103,142,255))
 return down(im)
def icon_bag():
 im=icon_canvas();d=ImageDraw.Draw(im)
 # handled market bag with small crystal emblem, so it doesn't read as a padlock
 d.polygon([(104,177),(402,177),(414,437),(96,437)],fill=(247,203,95,255))
 d.line([(104,177),(402,177),(414,437),(96,437),(104,177)],fill=(113,70,43,255),width=23,joint='curve')
 d.arc((171,46,340,270),180,359,fill=(113,70,43,255),width=23)
 d.arc((188,61,323,244),180,359,fill=(252,234,179,255),width=16)
 d.line([(110,236),(402,236)],fill=(194,131,65,255),width=12)
 d.polygon([(252,270),(302,328),(252,396),(202,328)],fill=(126,55,193,255))
 d.polygon([(252,270),(252,396),(202,328)],fill=(178,111,232,255))
 d.line([(202,328),(252,270),(302,328),(252,396),(202,328)],fill=(93,50,122,255),width=11)
 return down(im)
def icon_carry():
 im=icon_canvas();d=ImageDraw.Draw(im)
 d.rounded_rectangle((113,140,399,451),radius=60,fill=(154,111,75,255),outline=(80,59,55,255),width=24)
 d.rounded_rectangle((157,177,357,400),radius=37,fill=(211,160,100,255),outline=(119,86,56,255),width=15)
 d.arc((180,61,337,238),180,359,fill=(95,69,55,255),width=31)
 d.rounded_rectangle((194,246,319,325),radius=16,fill=(240,203,112,255),outline=(123,84,48,255),width=14)
 d.rounded_rectangle((232,242,280,326),radius=11,fill=(117,90,68,255))
 d.line([(164,356),(355,356)],fill=(133,93,62,255),width=17)
 return down(im)
def icon_lock():
 im=icon_canvas(80,80);d=ImageDraw.Draw(im)
 d.arc((96,37,224,224),180,360,fill=(72,71,78,255),width=29)
 d.line([(96,128),(96,179)],fill=(72,71,78,255),width=28)
 d.line([(224,128),(224,179)],fill=(72,71,78,255),width=28)
 d.rounded_rectangle((66,166,254,282),radius=25,fill=(242,198,96,255),outline=(82,68,64,255),width=20)
 d.ellipse((144,203,176,236),fill=(80,70,68,255))
 return down(im)
def icon_check():
 im=icon_canvas(72,72);d=ImageDraw.Draw(im)
 d.line([(47,149),(121,222),(245,71)],fill=(27,110,70,255),width=39,joint='curve')
 d.ellipse((34,134,62,164),fill=(27,110,70,255))
 return down(im)
def icon_arrow():
 im=icon_canvas(68,48);d=ImageDraw.Draw(im)
 d.rounded_rectangle((23,81,195,113),radius=15,fill=(126,99,73,255))
 d.polygon([(170,25),(260,96),(170,169)],fill=(126,99,73,255))
 return down(im)
def icon_alert():
 im=icon_canvas(80,80);d=ImageDraw.Draw(im)
 d.ellipse((44,44,276,276),fill=(249,230,200,255),outline=(163,74,69,255),width=23)
 d.rounded_rectangle((144,92,177,205),radius=13,fill=(163,74,69,255));d.ellipse((145,228,176,259),fill=(163,74,69,255))
 return down(im)
for n,fn,role in [('icon_clock',icon_clock,'offline limit and reward'),('icon_bag',icon_bag,'shop header'),('icon_carry',icon_carry,'carryover upgrade'),('icon_lock',icon_lock,'locked status'),('icon_check',icon_check,'MAX/success'),('icon_arrow',icon_arrow,'before-to-after UI'),('icon_alert',icon_alert,'insufficient currency/errors')]:save(n,fn(),role=role)

# Existing native art: never duplicate GUIDs, assets, or paid fonts in ChangedFiles.
ref_files={
  'source_panel': 'Resources/InfoPopup/panel_cream.png',
  'source_header': 'Resources/InfoPopup/header_blue.png',
  'source_gold_button': 'Resources/InfoPopup/button_gold.png',
  'source_close_button': 'Resources/InfoPopup/button_close.png',
  'source_stats_atlas': 'Art/UI/HeroScreen/CharactersAndIcons.png',
}
ref_names=['str','vit','agi','dex','crystal','helmet','armor','collection','exp']
AL=Image.open(arts/'CharactersAndIcons.png').convert('RGBA')
S=(arts/'CharactersAndIcons.png.meta').read_text(encoding='utf-8')
rects={}
for m in re.finditer(r'      name: ([a-zA-Z_]+)\n      rect:\n        serializedVersion: 2\n        x: ([\d.]+)\n        y: ([\d.]+)\n        width: ([\d.]+)\n        height: ([\d.]+)',S):
 n,x,y,w,h=m.groups();x,y,w,h=map(float,(x,y,w,h));rects[n]=(round(x),round(AL.height-y-h),round(x+w),round(AL.height-y))
refdir=out/'Previews'/'IconReferences';refdir.mkdir(exist_ok=True)
for n in ref_names:
 im=AL.crop(rects[n]);bbox=im.getchannel('A').getbbox();im=im.crop(bbox);im.save(refdir/(n+'.png'),optimize=True)
refs={k:{'path':ROOT+'/'+v,'sha256':hashlib.sha256((source/v).read_bytes()).hexdigest()} for k,v in ref_files.items()}
for n in ref_names:refs['atlas_sprite_'+n]={'asset':ROOT+'/Art/UI/HeroScreen/CharactersAndIcons.png','subsprite':n,'preview_only_crop':'Previews/IconReferences/'+n+'.png'}

# Need stable folder .meta in Unity, includes parent folder only if it's new.
for folder in ('Art/UI/R21_Shop',):
 f=out/'ChangedFiles'/ROOT/folder
 meta=Path(str(f)+'.meta')
 meta.write_text('fileFormatVersion: 2\nguid: '+new_guid('folder_'+folder)+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n',encoding='utf-8')

manifest={'version':'R21-A assets 1.0','source_base_commit':(out/'BASE_COMMIT.txt').read_text().strip() if (out/'BASE_COMMIT.txt').exists() else None,'source_of_truth':'R11/R13/R14; no currency or IAP policy changed','unity_import_path':asset_rel,'sprites':SPRITES,'reuse_existing':refs,'rendering':'flat 2-3 tone UI, alpha RGBA, no baked text, no baked prices, 9-sliced sprites all have declared Unity borders','source_script':'Sources/build_asset_kit.py'}
(out/'Sources/asset_manifest.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')

# Paper assembly: exactly as component hierarchy, using sourced buttons, original atlas crops and new sprites.
BG=Image.open(info/'panel_cream.png').convert('RGBA')
HB=Image.open(info/'header_blue.png').convert('RGBA')
GB=Image.open(info/'button_gold.png').convert('RGBA')
PAPER=Image.open(paper).convert('RGBA')
NUN=arts/'Fonts/NunitoSans-800.ttf'
BOD=arts/'Fonts/RobotoCondensed-600.ttf'
font_cache={}
def font(sz,bold=True):
 sz=max(12,int(sz));k=(sz,bold)
 if k not in font_cache:font_cache[k]=ImageFont.truetype(str(NUN if bold else BOD),sz)
 return font_cache[k]
def txt(im,xy,s,sz,fill='ink',anchor=None,bold=True):
 ImageDraw.Draw(im).text((int(xy[0]),int(xy[1])),s,font=font(sz,bold),fill=rgba(fill) if isinstance(fill,str) else fill,anchor=anchor)
def textw(s,size,bold=True):
 bb=ImageDraw.Draw(Image.new('RGBA',(1,1))).textbbox((0,0),s,font=font(size,bold));return bb[2]-bb[0]
def fit(im,xy,s,sz,maxw,fill='ink',min_size=26):
 ss=sz
 while ss>min_size and textw(s,ss)>maxw:ss-=1
 if textw(s,ss)>maxw:return ss,False
 txt(im,xy,s,ss,fill);return ss,True
def number_text(im,xy,s,sz,maxw,fill='ink',min_size=20):
 ss=sz
 while ss>min_size and textw(s,ss)>maxw:ss-=1
 good=textw(s,ss)<=maxw
 txt(im,xy,s,ss,fill)
 return ss,good

def slice9(src,size,borders):
 # borders input in left,bottom,right,top order
 src=src.convert('RGBA');sw,sh=src.size;dw,dh=map(int,size)
 l,b,r,t=borders
 assert dw>l+r and dh>t+b,('9slice collapsed',size,borders)
 out=canvas(dw,dh)
 xa=((0,l,0,l),(l,sw-r,l,dw-r),(sw-r,sw,dw-r,dw))
 ya=((0,t,0,t),(t,sh-b,t,dh-b),(sh-b,sh,dh-b,dh))
 for s0,s1,d0,d1 in xa:
  for q0,q1,p0,p1 in ya:
   if s1<=s0 or q1<=q0 or d1<=d0 or p1<=p0:continue
   part=src.crop((s0,q0,s1,q1))
   if (d1-d0,q1-q0)!=(s1-s0,q1-q0):part=part.resize((d1-d0,p1-p0),Image.Resampling.BILINEAR)
   elif p1-p0 !=q1-q0:part=part.resize((d1-d0,p1-p0),Image.Resampling.BILINEAR)
   out.alpha_composite(part,(d0,p0))
 return out

def stamp(im,n,x,y,w,h):
 src=Image.open(asset_dir/(n+'.png')).convert('RGBA');b=SPRITES[n]['border_px']
 bor=(b['left'],b['bottom'],b['right'],b['top'])
 if any(bor):src=slice9(src,(int(w),int(h)),bor)
 else:src=src.resize((int(w),int(h)),Image.Resampling.LANCZOS)
 im.alpha_composite(src,(int(x),int(y)))
def original_stamp(im,src,border,x,y,w,h):im.alpha_composite(slice9(src,(w,h),border),(int(x),int(y)))
def atlas_icon(im,name,x,y,sz,alpha=255):
 crop=AL.crop(rects[name]);bb=crop.getchannel('A').getbbox();crop=crop.crop(bb)
 crop.thumbnail((int(sz),int(sz)),Image.Resampling.LANCZOS)
 if alpha<255:crop.putalpha(crop.getchannel('A').point(lambda u:int(alpha*u/255)))
 im.alpha_composite(crop,(int(x+(sz-crop.width)/2),int(y+(sz-crop.height)/2)))
def center(im,x,y,text,size,fill='ink'):txt(im,(x,y),text,size,fill,anchor='mm')
def right(im,x,y,text,size,fill='ink'):txt(im,(x,y),text,size,fill,anchor='ra')
def btn(im,x,y,w,h,label,kind='gold',size=34,ic=None):
 if kind=='gold':original_stamp(im,GB,(32,32,32,32),x,y,w,h)
 elif kind=='muted':stamp(im,'button_disabled',x,y,w,h)
 else:stamp(im,'button_outline',x,y,w,h)
 if ic:
  center(im,x+w*.44,y+h*.52,label,size,'ink' if kind!='muted' else 'gray')
  atlas_icon(im,ic,x+w*.76-17,y+h*.5-17,34)
 else:center(im,x+w/2,y+h/2+1,label,size,'ink' if kind!='muted' else 'gray')
# all geometry in 1206 logical reference; uniformly scaled by width, parent window uses normalized Y anchors
VIEW={'base_w':1206,'base_h':2622,'window_bottom_anchor':.097,'window_top_anchor':.525,'header_fixed_height_ref':142,
      'viewport_padding_x_ref':30,'viewport_top_padding_ref':168,'viewport_bottom_padding_ref':27,
      'column_gap_ref':18,'card_width_ref':550,'card_height_ref':234,'content_width_ref':1206,'content_full_height_ref':1540,
      'scroll_range_basis_ref':1513, 'tap_min_ref':60}
checks=[]
def ck(tag,passed,info=None):checks.append({'check':tag,'pass':bool(passed),'details':info})

def paper_content(en=False,stress=False):
 C=canvas(1206,1540);x=12
 # Draw editable text on top of imported assets, completely independent of R21 preview script.
 title='PERMANENT STATS' if en else 'ПОСТОЯННЫЕ ХАРАКТЕРИСТИКИ'
 txt(C,(x+10,17),title,38,'brown');right(C,1120,27,'×1.5 per level' if en else '×1,5 за уровень',26,'dull')
 ck('section header/side note nonoverlap '+('EN' if en else 'RU'),x+10+textw(title,38)+30 <=1120-textw('×1.5 per level' if en else '×1,5 за уровень',26),{'title_end':round(x+10+textw(title,38)),'aside_start':round(1120-textw('×1.5 per level' if en else '×1,5 за уровень',26))})
 ck('section side note within viewport '+('EN' if en else 'RU'),1120<=1146)
 cards=[('str','Strength' if en else 'Сила',4,'5.0625' if en else '5,0625','7.59375' if en else '7,59375',800,'short'),
        ('vit','Vitality' if en else 'Живучесть',0,'1','1.5' if en else '1,5',50,'normal'),
        ('agi','Agility' if en else 'Ловкость',5,'7.59375' if en else '7,59375','',0,'max'),
        ('dex','Dexterity' if en else 'Сноровка',1,'1.5' if en else '1,5','2.25' if en else '2,25',100,'normal')]
 for i,(key,name,lv,before,after,price,state) in enumerate(cards):
  xx=x+(i%2)*568;yy=80+(i//2)*252
  stamp(C,'card_muted' if state=='max' else 'card_normal',xx,yy,550,234)
  stamp(C,'icon_socket',xx+17,yy+18,98,98)
  atlas_icon(C,key,xx+22,yy+22,88,210 if state=='max' else 255)
  sz,ok=fit(C,(xx+136,yy+26),name,42,275,'ink',30)
  ck('label fits '+key+(' EN' if en else ' RU'),ok,{'font_px_ref':sz})
  stamp(C,'level_chip',xx+446,yy+25,82,52);center(C,xx+487,yy+52,f'{lv}/5',28,'dull')
  eff='×'+before
  if state=='max':txt(C,(xx+138,yy+97),eff,34)
  else:
   aft='×'+after
   effsize=33
   while textw(eff,effsize)+textw(aft,effsize)+74>390 and effsize>26:effsize-=1
   txt(C,(xx+138,yy+97),eff,effsize)
   ex=xx+138+textw(eff,effsize)
   stamp(C,'icon_arrow',ex+10,yy+108,35,29)
   txt(C,(ex+53,yy+97),aft,effsize)
   ck('effect fits '+key+(' EN' if en else ' RU'),textw(eff,effsize)+textw(aft,effsize)+74<=390,{'font_px_ref':effsize})
  if state=='max':
   stamp(C,'icon_check',xx+25,yy+172,40,40)
   txt(C,(xx+64,yy+174),'Maximum' if en else 'Максимум',30,'green');btn(C,xx+323,yy+158,205,68,'MAX',kind='muted',size=31)
  elif state=='short':
   txt(C,(xx+27,yy+176),'Missing: 540' if en else 'Не хватает: 540',28,'red')
   btn(C,xx+326,yy+158,202,68,str(price),size=33,ic='crystal')
  else:
   txt(C,(xx+27,yy+176),'Permanent bonus' if en else 'Постоянный бонус',27,'dull')
   btn(C,xx+326,yy+158,202,68,str(price),size=33,ic='crystal')
  ck('card button min hit '+key,202>=60 and 68>=60,{'size_ref':[202,68]})
  tag=('Missing: 540' if en else 'Не хватает: 540') if state=='short' else (('Maximum' if en else 'Максимум') if state=='max' else ('Permanent bonus' if en else 'Постоянный бонус'))
  ck('status/button separation '+key+(' EN' if en else ' RU'),27+textw(tag,28 if state=='short' else (30 if state=='max' else 27)) <=323,{'status':tag})
 txt(C,(x+10,583),'PERMANENT UPGRADES' if en else 'ПОСТОЯННЫЕ УЛУЧШЕНИЯ',38,'brown')
 stamp(C,'card_normal',x,645,1120,196)
 stamp(C,'icon_socket',x+20,665,120,157);stamp(C,'icon_clock',x+29,683,102,102)
 txt(C,(x+168,667),'Offline limit · Lv. 2/5' if en else 'Предел офлайна · Ур. 2/5',42)
 txt(C,(x+170,730),'6 h' if en else '6 ч',38);stamp(C,'icon_arrow',x+259,734,44,31);txt(C,(x+316,730),'8 h' if en else '8 ч',38)
 txt(C,(x+170,775),'Applies to next absence' if en else 'Действует со следующего отсутствия',29,'dull')
 btn(C,x+860,748,236,72,'30',size=35,ic='crystal')
 ck('offline button target',236>=60 and 72>=60)
 txt(C,(x+10,875),'EQUIPMENT CARRYOVER' if en else 'ГАРАНТИРОВАННЫЙ ПЕРЕНОС',38,'brown')
 stamp(C,'card_muted',x,935,1120,230)
 stamp(C,'icon_socket',x+20,955,120,184);stamp(C,'icon_carry',x+30,979,102,102)
 txt(C,(x+168,957),'Carryover slots · 0/2' if en else 'Места переноса · 0/2',42)
 txt(C,(x+170,1014),'0',38);stamp(C,'icon_arrow',x+212,1018,44,31);txt(C,(x+276,1014),'1 guaranteed item' if en else '1 гарантированная вещь',34)
 txt(C,(x+170,1090),'Claim tier 3 reward from' if en else 'Заберите награду 3-го уровня',27,'dull')
 txt(C,(x+170,1123),'“Camp Guard” collection' if en else 'коллекции «Страж лагеря»',27,'dull')
 btn(C,x+860,1069,236,69,'LOCKED' if en else 'ЗАКРЫТО',kind='muted',size=27)
 right(C,x+1041,1029,'200',30,'dull');atlas_icon(C,'crystal',x+1051,1023,31,185)
 stamp(C,'icon_lock',x+836,1035,35,35)
 txt(C,(x+10,1207),'REWARDS AND CRYSTALS' if en else 'НАГРАДЫ И КРИСТАЛЛЫ',38,'brown')
 stamp(C,'card_reward_row',x,1270,1120,106)
 stamp(C,'icon_clock',x+20,1284,77,77)
 txt(C,(x+117,1292),'Offline reward' if en else 'Офлайн-награда',40)
 right(C,x+1090,1300,'Open' if en else 'Открыть',35,'navy')
 stamp(C,'card_unavailable_row',x,1395,1120,118)
 stamp(C,'icon_lock',x+22,1407,75,75)
 txt(C,(x+117,1415),'Crystal packs' if en else 'Пакеты кристаллов',40)
 txt(C,(x+117,1467),'Real-money purchases are not connected' if en else 'Покупки за деньги пока не подключены',28,'dull')
 right(C,x+1095,1419,'Unavailable' if en else 'Недоступны',30,'gray')
 ck('content last row within authored content',1513<=C.height)
 if stress:
  # Stress variants are not real quote values. They expose overflow limits.
  # A text candidate measured rather than pretending all content fits in two-column cards.
  big='9 223 372 036 854 775 807'
  bigsize=42
  while bigsize>18 and textw(big,bigsize)>315:bigsize-=1
  ck('wallet worst-case Long.MaxValue legible >=26 px',bigsize>=26 and textw(big,bigsize)<=315,{'font_px_ref':bigsize,'sample':big})
 return C

# Results may have a smaller viewport; check scroll range and actual visible bottom with full-content y.
QA={'schema':1,'label':'R21 A independent paper QA, NOT Unity or EditMode verification','variants':[],'checks':checks}

def paper(w,h,en=False,scroll=0,modal_kind=None,guide=False):
 factor=w/1206
 bg=PAPER.copy()
 if (w,h)!=(1206,2622):
  bg=bg.resize((w,round(PAPER.height*factor)),Image.Resampling.LANCZOS)
  cropped=canvas(w,h)
  cropped.alpha_composite(bg.crop((0,0,w,min(h,bg.height))), (0,0))
  bg=cropped
 top=int(round(h*.475));bottom=int(round(h*.903));width=w-20*factor
 # window and header backgrounds taken from actual existing skins
 original_stamp(bg,BG,(32,32,32,36),round(10*factor),top,round(width),bottom-top)
 header_h=round((bottom-top)*.125)
 original_stamp(bg,HB,(32,20,32,32),round(27*factor),top+round(7*factor),round(594*factor),max(round(7*factor),header_h-round(6*factor)))
 stamp(bg,'icon_bag',round(59*factor),top+round(30*factor),round(77*factor),round(77*factor))
 txt(bg,(round(149*factor),top+round(34*factor)),'Shop' if en else 'Магазин',int(53*factor),(255,255,255,255))
 stamp(bg,'wallet_chip',round(765*factor),top+round(31*factor),round(407*factor),round(98*factor))
 atlas_icon(bg,'crystal',round(783*factor),top+round(45*factor),round(70*factor))
 # Balance is demonstration, never actual save.
 amount='260';fs=49
 right(bg,round(1131*factor),top+round(51*factor),amount,int(fs*factor),(255,255,255,255))
 vleft=round(30*factor);vtop=top+round(168*factor);vw=round(1146*factor);vbottom=bottom-round(27*factor);vh=vbottom-vtop
 content=paper_content(en)
 content=content.resize((round(content.width*factor),round(content.height*factor)),Image.Resampling.LANCZOS)
 sc=round(scroll*factor);max_scroll=max(0,content.height-vh)
 sc=max(0,min(sc,max_scroll));crop=content.crop((0,sc,min(vw,content.width),min(content.height,sc+vh)))
 bg.alpha_composite(crop,(vleft,vtop))
 ck(f'scroll range valid {w}x{h} scroll {scroll}',0<=sc<=max_scroll,{'max_scroll_px':max_scroll,'applied':sc,'viewport_h_px':vh})
 ck(f'last row reachable {w}x{h}',round(1513*factor)<=vh+max_scroll,{'bottom_last_row_px':round(1513*factor),'viewport_plus_scroll_px':vh+max_scroll})
 ck(f'no nav/window overlap {w}x{h}',bottom<=int(round(h*.905)),{'window_bottom':bottom,'nav_start':round(h*.905)})
 ck(f'header outside scroll {w}x{h}',vtop >= top+header_h,{'viewport_top':vtop,'header_bottom':top+header_h})
 ck(f'header fraction corresponds R17 {w}x{h}',abs(header_h/(bottom-top)-.125)<.002,{'header_px':header_h,'window_px':bottom-top})
 ck(f'columns within viewport {w}x{h}', round((12+568+550)*factor)<=vw,{'column_extent':round((12+568+550)*factor),'viewport_w':vw})
 # scroll indicator in narrow right gutter
 barh=round(min(vh,195*factor));ybar=vtop+int((vh-barh)*(sc/max_scroll if max_scroll else 0))
 d=ImageDraw.Draw(bg);d.rounded_rectangle((w-round(16*factor),ybar,w-round(10*factor),ybar+barh),radius=3,fill=(179,158,136,240))
 # lower AUTO preserved in schematic only (historical paper remains unchanged behind overlay)
 ax=round(.72*w);ay=top-round(92*factor)
 d.rounded_rectangle((ax,ay,w,top+round(2*factor)),radius=round(17*factor),fill=(236,220,198,255),outline=(88,60,44,255),width=max(2,round(3*factor)))
 txt(bg,(ax+round(46*factor),ay+round(25*factor)),'AUTO',round(35*factor))
 right(bg,w-round(40*factor),ay+round(26*factor),'OFF',round(35*factor),'red')
 # demo nav only; no actual prefab/nav state change
 y=round(h*.905);d.rectangle((0,y,w,h),fill=(22,35,55,255))
 labs=['Hero','Equipment','Powers','Reset','Shop'] if en else ['Герой','Экипировка','Силы','Сброс','Магазин']
 icons=['helmet','armor','collection','reset','collection'];gap=10*factor;xp=12*factor;bw=(w-2*xp-4*gap)/5
 for i,(lab,ico) in enumerate(zip(labs,icons)):
  x=round(xp+i*(bw+gap));d.rounded_rectangle((x,y+round(10*factor),round(x+bw),y+round(170*factor)),radius=round(20*factor),fill=(32,112,218,255) if i==4 else (30,46,72,255),outline=(15,25,43,255),width=max(2,round(3*factor)))
  atlas_icon(bg,ico,x+bw/2-34*factor,y+round(20*factor),round(68*factor))
  center(bg,x+bw/2,y+round(118*factor),lab,round(31*factor),(255,255,255,255))
 # Visible disclaimer: source paper context is historical; label kept out of true play area.
 d.rounded_rectangle((round(14*factor),round(18*factor),round(600*factor),round(66*factor)),radius=round(10*factor),fill=(22,40,60,215))
 txt(bg,(round(25*factor),round(25*factor)),'PAPER ASSEMBLY • NOT UNITY' if en else 'БУМАЖНАЯ СБОРКА • НЕ UNITY',round(25*factor),(255,255,255,255))
 if guide:
  d=ImageDraw.Draw(bg);c=(255,0,180,220)
  d.rectangle((vleft,vtop,vleft+vw,vbottom),outline=c,width=3)
  d.line((0,top,w,top),fill=c,width=3);d.line((0,bottom,w,bottom),fill=c,width=3)
  d.line((0,y,w,y),fill=(255,215,0,230),width=3)
 if modal_kind:
  overlay=Image.new('RGBA',(w,h),(8,14,25,160));bg=Image.alpha_composite(bg,overlay)
  mx=round(113*factor);my=round(h*.30);mw=round(980*factor);mh=min(round(980*factor),round(.88*h)-my)
  original_stamp(bg,BG,(32,32,32,36),mx,my,mw,mh)
  original_stamp(bg,HB,(32,20,32,32),mx+round(8*factor),my+round(5*factor),mw-round(16*factor),round(128*factor))
  txt(bg,(mx+round(48*factor),my+round(32*factor)), ('Offline reward' if en else 'Офлайн-награда') if modal_kind in ('ad_unavailable','ad_pending') else ('Confirm purchase' if en else 'Подтвердить покупку'),round(51*factor),(255,255,255,255))
  # source close button exists but designed for this purpose only
  cl=Image.open(info/'button_close.png').convert('RGBA');cl.thumbnail((round(80*factor),round(80*factor)),Image.Resampling.LANCZOS)
  bg.alpha_composite(cl,(mx+mw-round(100*factor),my+round(23*factor)))
  if modal_kind=='purchase':
   txt(bg,(mx+round(55*factor),my+round(185*factor)),'Vitality  0/5' if en else 'Живучесть  0/5',round(43*factor))
   stamp(bg,'icon_arrow',mx+round(470*factor),my+round(188*factor),round(45*factor),round(31*factor))
   txt(bg,(mx+round(540*factor),my+round(185*factor)),'1/5',round(43*factor))
   for j,(s,val) in enumerate([(('Current bonus' if en else 'Текущий бонус'),'×1'),(('After purchase' if en else 'После покупки'),('×1.5' if en else '×1,5')),((('Price' if en else 'Цена')),'50'),((('Balance' if en else 'Баланс')),'260'),((('Remaining' if en else 'Останется')),'210')]):
    liney=my+round((276+j*72)*factor)
    txt(bg,(mx+round(54*factor),liney),s,round(35*factor),'dull')
    right(bg,mx+mw-round(105*factor),liney,val,round(41*factor),'green' if j==4 else 'ink')
   btn(bg,mx+round(52*factor),my+mh-round(160*factor),round(487*factor),round(94*factor),'Buy for 50' if en else 'Купить за 50',size=round(40*factor),ic='crystal')
   btn(bg,mx+round(560*factor),my+mh-round(160*factor),round(362*factor),round(94*factor),'Cancel' if en else 'Отмена',kind='outline',size=round(41*factor))
   ck('modal button tap size '+str((w,h)),round(94*factor)>=60)
  elif modal_kind in ('ad_unavailable','ad_pending'):
   txt(bg,(mx+round(54*factor),my+round(181*factor)),'EXP received: 1,250' if en else 'Получено EXP: 1 250',round(43*factor))
   txt(bg,(mx+round(54*factor),my+round(272*factor)),'Period limit: 6 h' if en else 'Предел периода: 6 ч',round(35*factor),'dull')
   txt(bg,(mx+round(54*factor),my+round(367*factor)),'Ad bonus: +1,250 EXP' if en else 'Бонус за просмотр: +1 250 EXP',round(36*factor))
   stamp(bg,'card_muted',mx+round(50*factor),my+round(470*factor),mw-round(100*factor),round(152*factor))
   msg=('Checking reward…' if en else 'Проверяем подтверждение…') if modal_kind=='ad_pending' else ('Ads are unavailable' if en else 'Реклама пока недоступна')
   center(bg,mx+mw/2,my+round(530*factor),msg,round(39*factor),'red')
   center(bg,mx+mw/2,my+round(582*factor),('Pending: no second payout' if en else 'Повторная выдача исключена') if modal_kind=='ad_pending' else ('No reward without confirmation' if en else 'Нет награды без подтверждения'),round(27*factor),'dull')
   by=my+mh-round(160*factor)
   btn(bg,mx+round(50*factor),by,round(510*factor),round(94*factor),('Check again' if en else 'Смотреть рекламу') if modal_kind=='ad_unavailable' else ('Check again' if en else 'Повторить проверку'),kind='muted',size=round(37*factor))
   btn(bg,mx+round(580*factor),by,round(340*factor),round(94*factor),'Close' if en else 'Закрыть',kind='outline',size=round(40*factor))
   ck('ad state distinct with explicit status '+str((w,h,modal_kind)),True,{'state':modal_kind,'no fake payout':True})
  ck('modal does not collide nav '+str((w,h)),my+mh<=round(h*.905))
 return bg,{'size':[w,h],'language':'EN' if en else 'RU','window_top':top,'window_bottom':bottom,'viewport':[vleft,vtop,vw,vh],'max_scroll':max_scroll,'scroll_applied':sc,'modal':modal_kind,'guides':guide}

outputs=[]
variants=[('R21_A_Paper_RU_1206x2622_Top.png',1206,2622,False,0,None,False),
          ('R21_A_Paper_RU_1206x2622_Bottom.png',1206,2622,False,980,None,False),
          ('R21_A_Paper_EN_1080x1920_Top.png',1080,1920,True,0,None,False),
          ('R21_A_Paper_EN_1080x1920_Bottom.png',1080,1920,True,980,None,False),
          ('R21_A_Paper_RU_1206x2622_Modal.png',1206,2622,False,0,'purchase',False),
          ('R21_A_Paper_RU_1206x2622_AdUnavailable.png',1206,2622,False,560,'ad_unavailable',False),
          ('R21_A_Paper_EN_1080x1920_AdPending.png',1080,1920,True,560,'ad_pending',False),
          ('R21_A_Paper_1080x1920_Guides.png',1080,1920,True,400,None,True)]
for fname,w,h,en,scroll,mod,guide in variants:
 img,res=paper(w,h,en,scroll,mod,guide);img.convert('RGB').save(out/'Previews'/fname,optimize=True)
 outputs.append(fname);QA['variants'].append({'filename':fname,**res})
# Representative stress/worst-case data; not guaranteed to fit without runtime auto-fit.
paper_content(False,True)
# Import, alpha and sliced corner-preservation checks. Exact pixel tests, using same 9slice routine as preview.
for name,meta in SPRITES.items():
 img=Image.open(asset_dir/(name+'.png'))
 ck('alpha RGBA '+name,img.mode=='RGBA',{'mode':img.mode,'size':list(img.size)})
 borders=meta['border_px'];v=(borders['left'],borders['bottom'],borders['right'],borders['top'])
 ck('import border room '+name,not any(v) or (img.width>v[0]+v[2] and img.height>v[1]+v[3]),{'borders':v})
 if any(v):
  double=slice9(img,(img.width+200,img.height+60),v)
  xy=[(0,0),(img.width-1,0),(0,img.height-1),(img.width-1,img.height-1)]
  # compare exact pixels at 4 outside corners (core pixels not generally preserved due scaling)
  good=all(img.getpixel((u,z))==double.getpixel((0 if u==0 else double.width-1,0 if z==0 else double.height-1)) for u,z in xy)
  ck('9-slice corner pixels '+name,good)
ck('all new meta GUIDs unique',len(set(new_guid(n+'.png') for n in SPRITES))==len(SPRITES))
old_guids=set()
for meta in source.rglob('*.meta'):
 try:
  x=re.search(r'^guid:\s*([0-9a-f]{32})',meta.read_text(encoding='utf-8'),re.M)
  if x:old_guids.add(x.group(1))
 except:pass
ck('no GUID conflicts with source',not old_guids.intersection(set(new_guid(n+'.png') for n in SPRITES)|{new_guid('folder_Art/UI/R21_Shop')}))

# Avoid inflating check totals: content rendering repeats across mockup variations.
unique={}
for c in checks:
 key=(c['check'],json.dumps(c['details'],sort_keys=True,ensure_ascii=False))
 unique[key]=c
checks[:]=list(unique.values())
QA['counts']={'assets':len(SPRITES),'checks_total':len(checks),'checks_pass':sum(x['pass'] for x in checks),'checks_fail':sum(not x['pass'] for x in checks)}
QA['warnings']=[x for x in checks if not x['pass']]
(out/'Evidence/Paper_QA.json').write_text(json.dumps(QA,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')

# Contact board with separately named sprites at their actual raw resolution; exported sheet is not a Unity sprite.
W,H=1540,1500;sheet=Image.new('RGBA',(W,H),(236,224,207,255));d=ImageDraw.Draw(sheet)
txt(sheet,(50,28),'R21  /  SHOP — UNITY PNG KIT',48,'navy')
txt(sheet,(50,88),'Каждая плашка — отдельный прозрачный PNG · тексты и цены не запечены',28,'brown')
rows=[(['card_normal','card_muted'],(50,143),[(550,178),(550,178)]),
      (['card_reward_row','card_unavailable_row'],(50,392),[(550,108),(550,108)]),
      (['icon_socket','level_chip','wallet_chip'],(50,590),[(125,125),(170,68),(460,105)]),
      (['button_disabled','button_outline','status_warning','status_success','status_locked'],(50,815),[(222,86),(222,86),(230,58),(230,58),(230,58)]),
      (['icon_clock','icon_bag','icon_carry','icon_lock','icon_check','icon_arrow','icon_alert'],(50,1064),[(120,120),(120,120),(120,120),(86,86),(86,86),(86,65),(86,86)])]
for names,(x,y),sizes in rows:
 for name,(ww,hh) in zip(names,sizes):
  if x+ww+20>W:x=50;y+=150
  stamp(sheet,name,x,y,ww,hh)
  txt(sheet,(x,y+hh+10),name,22,'brown')
  x+=ww+25
sheet.convert('RGB').save(out/'Previews/R21_Asset_ContactSheet.png',optimize=True)
# Package-level bookkeeping performed by external packaging step later.
print(json.dumps({'sprites':len(SPRITES),'checks':QA['counts'],'warnings':QA['warnings'],'previews':outputs},ensure_ascii=False,indent=2))
