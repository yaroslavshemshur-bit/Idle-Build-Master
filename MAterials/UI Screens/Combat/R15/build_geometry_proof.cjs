/* Offline design proof. Reads project assets; writes only this directory.
   No Unity, Git, asset import, scene access or dependency installation.
   Usage: node "MAterials/UI Screens/Combat/R15/build_geometry_proof.cjs"
   Optional SHARP_MODULE points to an already installed sharp package. */
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const sharp = require(process.env.SHARP_MODULE || 'C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const out = __dirname;
const compact = !process.argv.includes('--baseline');
const prefix = compact ? 'Compact_' : '';
const repo = path.resolve(out, '../../../..');
const unity = 'Unity Project [Idle build master]/IdleRPGBuildMaster/';
const art = unity + 'Assets/Project/Art/UI/';
const files = {
  atlas: art+'HeroScreen/CharactersAndIcons.png',
  hob: art+'EnemySprites/enemy_hobgoblin_guard.png',
  boss: art+'EnemySprites/enemy_goblin_chieftain.png',
  lower: 'MAterials/UI Screens/World/Mockups/World_Locations_v1.png',
  hud: unity+'Assets/Project/Prefabs/UI/HeroScreen/ActorHud.prefab',
  shell: unity+'Assets/Project/Prefabs/UI/HeroScreen/UiRoot.prefab',
};
const read = p => fs.readFileSync(path.join(repo,p));
const xml = s => String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&apos;'}[c]));
const n = x => Math.round(x*100)/100;
const rect = (x,y,w,h) => ({x,y,w,h});
const right = a=>a.x+a.w, bottom=a=>a.y+a.h;
const expand=(a,p)=>rect(a.x-p,a.y-p,a.w+2*p,a.h+2*p);
const overlap=(a,b)=> Math.min(right(a),right(b))>Math.max(a.x,b.x)+.1 && Math.min(bottom(a),bottom(b))>Math.max(a.y,b.y)+.1;
const intersection=(a,b)=>rect(Math.max(a.x,b.x),Math.max(a.y,b.y),Math.max(0,Math.min(right(a),right(b))-Math.max(a.x,b.x)),Math.max(0,Math.min(bottom(a),bottom(b))-Math.max(a.y,b.y)));
const contains=(a,b)=>b.x>=a.x-.01&&b.y>=a.y-.01&&right(b)<=right(a)+.01&&bottom(b)<=bottom(a)+.01;
const sha=b=>crypto.createHash('sha256').update(b).digest('hex');
const linkedImages=new Map();
function linkedSvg(svg){return svg.replace(/data:image\/png;base64,[A-Za-z0-9+/=]+/g,s=>linkedImages.get(sha(Buffer.from(s.split(',')[1],'base64')))||s);}
function parsePrefab(p){
  const blocks=read(p).toString().split(/(?=--- !u!)/), names=new Map(), rows={};
  for(const b of blocks)if(b.startsWith('--- !u!1 '))names.set((b.match(/&(-?\d+)/)||[])[1],{name:(b.match(/m_Name: (.*)/)||[])[1]?.trim(),active:(b.match(/m_IsActive: (\d)/)||[])[1]==='1'});
  for(const b of blocks)if(b.startsWith('--- !u!224 ')){
    const obj=names.get((b.match(/m_GameObject: \{fileID: (-?\d+)/)||[])[1]);if(!obj)continue;
    const v=k=>{const m=b.match(new RegExp(k+': \\{x: ([^,]+), y: ([^}]+)'));return m?[+m[1],+m[2]]:null};
    rows[obj.name]={...obj,min:v('m_AnchorMin'),max:v('m_AnchorMax'),size:v('m_SizeDelta'),position:v('m_AnchoredPosition')};
  }
  return rows;
}
const hudPrefab=parsePrefab(files.hud), shell=parsePrefab(files.shell);
const profiles=[
  {id:'1206x2622_safe',w:1206,h:2622,top:180,bot:102,note:'Синтетический профиль: верх 180 / низ 102 px'},
  {id:'1080x1920_safe',w:1080,h:1920,top:72,bot:48,note:'Синтетический профиль: верх 72 / низ 48 px'},
  {id:'1206x2622_zero',w:1206,h:2622,top:0,bot:0,note:'Контроль без системных отступов'},
  {id:'1080x1920_stress',w:1080,h:1920,top:144,bot:96,note:'Стресс-профиль: верх 144 / низ 96 px'},
];
const states=[...Array.from({length:6},(_,i)=>({id:String(i+1),title:`${i+1} враг${i===0?'':i<4?'а':'ов'}`,slots:Array.from({length:i+1},(_,j)=>j+1)})),
  {id:'boss',title:'Босс · один противник',slots:[]},
  ...Array.from({length:6},(_,i)=>({id:'death_'+(i+1),title:`После гибели №${i+1}`,slots:[1,2,3,4,5,6].filter(v=>v!==i+1)})),
  {id:'wide',title:'Шесть широких стражей',slots:[1,2,3,4,5,6],wide:true},
];
const images={}, sprites={};
async function source(id,p){const b=read(p),m=await sharp(b).metadata();linkedImages.set(sha(b),xml(path.relative(out,path.join(repo,p)).split(path.sep).join('/')));images[id]={data:'data:image/png;base64,'+b.toString('base64'),w:m.width,h:m.height};return {b,m};}
async function alphaBounds(id,imgId,crop){
  const im=images[imgId];const raw=await sharp(Buffer.from(im.data.split(',')[1],'base64')).ensureAlpha().raw().toBuffer();
  let left=im.w,top=im.h,rightEdge=0,bot=0;
  for(let y=crop.y;y<crop.y+crop.h;y++)for(let x=crop.x;x<crop.x+crop.w;x++)if(raw[(y*im.w+x)*4+3]>12){left=Math.min(left,x);top=Math.min(top,y);rightEdge=Math.max(rightEdge,x+1);bot=Math.max(bot,y+1);}
  sprites[id]={imgId,sourceCrop:crop,alpha:rect(left,top,rightEdge-left,bot-top),aspect:(rightEdge-left)/(bot-top)};
}
function partsToRects(root){
  const rs={};for(const key of ['Name','Hp','Health','Readiness','Target','EffectRow']){const v=hudPrefab[key];rs[key]=rect(root.x+v.min[0]*root.w,root.y+(1-v.max[1])*root.h,(v.max[0]-v.min[0])*root.w,(v.max[1]-v.min[1])*root.h);}return rs;
}
function layout(p,state,targetSlot){
  const W=p.w,H=p.h-p.top-p.bot,S=W/1206,dp=W/360;
  const panelY=p.top+.475*H,ground=rect(.06*W,p.top+.28*H,.91*W,(compact?.195:.19)*H);
  const controls=[];
  for(const name of ['Location','Stage','ExpHud','Settings','World','AutoPush']){
    const r=shell[name];controls.push({name,r:rect(r.min[0]*W,p.top+(1-r.max[1])*H,(r.max[0]-r.min[0])*W,(r.max[1]-r.min[1])*H),source:'saved prefab'});
  }
  // Only a reserved box, not a new control or approved R17 redesign.
  controls.push({name:'Коллекции · резерв R17',r:rect(.86*W,p.top+.166*H,.116*W,.052*H),source:'R15 reserved area'});
  const compactHeight=58*S, gap=8*dp;
  const lowerFoot=compact?panelY-10*S:p.top+.45*H;
  const maxBodyH=compact?Math.min(.085*H,(lowerFoot-(p.top+.218*H)-8*S-2*compactHeight-8*S-gap)/2):.085*H;
  const upperFoot=compact?Math.min(p.top+.34*H,lowerFoot-maxBodyH-compactHeight-4*S-gap):p.top+.34*H;
  const heroFoot=(upperFoot+lowerFoot)/2;
  const phase=state.id==='boss'?rect(.43*W,p.top+.155*H,.37*W,.035*H):null;
  if(phase)controls.push({name:'Фаза / Fortify',r:phase,source:'boss information reservation'});
  const actors=[];
  function actor(id,kind,x,y,target){
    const sp=sprites[kind],isBoss=kind==='boss';
    const scale=Math.min((isBoss?.38:.17)*W/sp.alpha.w,(isBoss?.16*H:maxBodyH)/sp.alpha.h);
    const w=sp.alpha.w*scale,h=sp.alpha.h*scale;
    const foot={x:x*W,y:p.top+y*H};
    const body=rect(foot.x-w/2,foot.y-h,w,h);
    // Readable unchanged prefab size. Put its last effects row 6 ref px above the body.
    const hw=hudPrefab.ActorHud.size[0]*S,hh=hudPrefab.ActorHud.size[1]*S;
    const root=compact?rect(foot.x-hw/2,body.y-4*S-compactHeight,hw,compactHeight):rect(foot.x-hw/2,body.y-6*S-(1-hudPrefab.EffectRow.min[1])*hh,hw,hh);
    const pieces=compact?{Health:rect(root.x+28*S,root.y,177*S,16*S),Readiness:rect(root.x+28*S,root.y+19*S,177*S,10*S),EffectRow:rect(root.x+28*S,root.y+33*S,177*S,22*S),Target:rect(root.x,root.y,23*S,23*S)}:partsToRects(root);
    const hitBody=compact?rect(foot.x-Math.max(w,hw,44*dp)/2,Math.min(root.y,foot.y-44*dp),Math.max(w,hw,44*dp),Math.max(foot.y-root.y,44*dp)):rect(foot.x-Math.max(w,44*dp)/2,foot.y-Math.max(h,44*dp),Math.max(w,44*dp),Math.max(h,44*dp));
    const envelope=rect(foot.x-w/2-8*S,foot.y-6*S,w+16*S,12*S);
    const hull=compact?root:rect(root.x,target?pieces.Target.y:pieces.Name.y,root.w,bottom(pieces.EffectRow)-(target?pieces.Target.y:pieces.Name.y));
    actors.push({id,kind,foot,body,root,pieces,hull,target,hitBody,groundEnvelope:envelope});
  }
  actor('hero','hero',.20,(heroFoot-p.top)/H,false);
  if(state.id==='boss')actor('boss','boss',.66,(heroFoot-p.top)/H,true);
  else for(const slot of state.slots){const kinds=['goblin','hob','archer','guard','hob','archer'];actor(String(slot),state.wide?'hob':kinds[slot-1],[.45,.66,.86][(slot-1)%3],((slot<=3?lowerFoot:upperFoot)-p.top)/H,slot===targetSlot);}
  const checks=[],failures=[];
  function check(name,ok,details){checks.push({name,ok,...details});if(!ok)failures.push({name,...details});}
  const safe=rect(0,p.top,W,H);
  check('participant_count',actors.length===(state.id==='boss'?2:state.slots.length+1),{});
  check('hero_between_rows',Math.abs(actors[0].foot.y-(upperFoot+lowerFoot)/2)<.01,{});
  if(state.id.startsWith('death_'))check('dead_slot_has_no_actor_or_hitbox',!actors.some(a=>a.id===state.id.split('_')[1]),{});
  for(const a of actors){
    check('body_inside_safe',contains(safe,a.body),{actor:a.id});
    check('foot_and_motion_on_ground',contains(ground,a.groundEnvelope),{actor:a.id});
    check('body_above_lower_panel',bottom(a.body)+6*S<=panelY,{actor:a.id});
    check('tap_min_44_design_units',a.hitBody.w>=44*dp-.01&&a.hitBody.h>=44*dp-.01,{actor:a.id});
    check('hud_above_lower_panel',bottom(a.hull)<=panelY,{actor:a.id});
    for(const c of controls){
      check('body_vs_top_hud',!overlap(a.body,c.r),{actor:a.id,control:c.name});
      check('actor_hud_vs_top_hud',!overlap(a.hull,c.r),{actor:a.id,control:c.name,intersection:intersection(a.hull,c.r)});
    }
  }
  for(let i=0;i<actors.length;i++)for(let j=i+1;j<actors.length;j++){
    const a=actors[i],b=actors[j],ids=[a.id,b.id];
    check('body_vs_body',!overlap(a.body,b.body),{actors:ids});
    check('body_tap_gap_8_design_units',!overlap(expand(a.hitBody,4*dp),expand(b.hitBody,4*dp)),{actors:ids});
    check('hud_vs_hud',!overlap(a.hull,b.hull),{actors:ids,intersection:intersection(a.hull,b.hull)});
    check('hud_vs_other_body',!overlap(a.hull,b.body),{actors:[a.id,b.id],intersection:intersection(a.hull,b.body)});
    check('hud_vs_other_body',!overlap(b.hull,a.body),{actors:[b.id,a.id],intersection:intersection(b.hull,a.body)});
    check('inspect_root_vs_other_body_tap',!overlap(a.root,b.hitBody)&&!overlap(b.root,a.hitBody),{actors:ids});
  }
  return {p,state,targetSlot,W,H,S,dp,panelY,ground,controls,actors,checks,failures,geometry:{upperFoot,lowerFoot,heroFoot,maxBodyH,compactHeight,gap}};
}
function render(L,debug=false){
  const {p,W,H,S,actors,panelY}=L,defs=[],els=[];
  const box=(r,fill,stroke='none',sw=1,rx=0,extra='')=>`<rect x="${n(r.x)}" y="${n(r.y)}" width="${n(r.w)}" height="${n(r.h)}" rx="${rx}" fill="${fill}" stroke="${stroke}" stroke-width="${sw}" ${extra}/>`;
  const text=(x,y,s,size=24,color='#213044',anchor='start',weight=500)=>`<text x="${n(x)}" y="${n(y)}" font-family="Arial, sans-serif" font-size="${n(size*S)}" fill="${color}" text-anchor="${anchor}" font-weight="${weight}">${xml(s)}</text>`;
  for(const [id,im] of Object.entries(images))defs.push(`<image id="im_${id}" width="${im.w}" height="${im.h}" href="${im.data}"/>`);
  function sprite(kind,r){const sp=sprites[kind],a=sp.alpha;const id='clip'+defs.length;defs.push(`<clipPath id="${id}">${box(r,'white')}</clipPath>`);const sc=r.w/a.w;return `<g clip-path="url(#${id})"><use href="#im_${sp.imgId}" transform="translate(${n(r.x-a.x*sc)} ${n(r.y-a.y*sc)}) scale(${sc})"/></g>`;}
  els.push(box(rect(0,0,W,p.h),'#122337'));
  els.push(box(rect(0,p.top,W,panelY-p.top),'#b8d7d5'));
  els.push(box(rect(0,p.top+.22*H,W,panelY-p.top-.22*H),'#d4c291'));
  els.push(box(rect(0,p.top+.22*H,W,3*S),'#99b5a2'));
  if(debug)els.push(box(L.ground,'#51b78a33','#1e8e65',3*S,0,'stroke-dasharray="12 8"'));
  // Existing lower-panel reference is contained, never stretched or redrawn.
  const lowerCrop={x:0,y:878,w:851,h:970}, area=rect(0,panelY,W,p.h-p.bot-panelY),scale=Math.min(area.w/lowerCrop.w,area.h/lowerCrop.h);
  const lr=rect((W-lowerCrop.w*scale)/2,area.y,lowerCrop.w*scale,lowerCrop.h*scale);
  defs.push(`<clipPath id="lowerClip">${box(lr,'white')}</clipPath>`);
  els.push(box(area,'#dbcbb5'));
  els.push(`<g clip-path="url(#lowerClip)"><use href="#im_lower" transform="translate(${n(lr.x)} ${n(lr.y-lowerCrop.y*scale)}) scale(${scale})"/></g>`);
  els.push(box(rect(0,panelY,W,4*S),'#377fc8'));
  for(const c of L.controls){
    const color=c.name==='Location'?'#916043':c.name==='AutoPush'?'#edbd42':c.source.includes('reserved')?'#b8d7d5':'#314b64';
    els.push(box(c.r,color,c.source.includes('reserved')?'#607784':'#182e43',2*S,10*S,c.source.includes('reserved')?'stroke-dasharray="8 6"':''));
    let lines=({Location:['1. Зелёные поля'],Stage:['Стадия 6 / 10','● ● ○ ○ ●'],ExpHud:['EXP 12.4K','Множитель ×2'],Settings:['Настройки'],World:['Мир'],AutoPush:['Автопродв.','ON'],'Фаза / Fortify':['Фаза / Fortify · резерв']})[c.name]||['Коллекции','резерв R17'];
    lines.forEach((s,i)=>els.push(text(c.r.x+c.r.w/2,c.r.y+c.r.h*(i+1)/(lines.length+1)+8*S,s,c.name==='Location'?27:22,c.source.includes('reserved')?'#314b64':'#fff','middle',700)));
  }
  const names={hero:'Герой',goblin:'Гоблин',guard:'Гоблин-страж',archer:'Разведчик',hob:'Хобгоблин-страж',boss:'Вождь гоблинов'};
  for(const a of actors){
    if(debug)els.push(box(a.hitBody,'none','#3d77c0',2*S,0,'stroke-dasharray="8 6"'));
    els.push(`<ellipse cx="${n(a.foot.x)}" cy="${n(a.foot.y)}" rx="${n(a.body.w*.36)}" ry="${n(5*S)}" fill="#5c543c" opacity=".22"/>`);
    els.push(sprite(a.kind,a.body));
    const r=a.pieces;
    // Text fitted to exact saved prefab cells; SVG fitting is NOT TextMeshPro verification.
    if(!compact){const title=names[a.kind],titleSize=Math.min(39, a.root.w/S/(title.length*.57));
    els.push(text(a.foot.x,r.Name.y+r.Name.h*.82,title,titleSize,'#14212b','middle',700));
    els.push(text(a.foot.x,r.Hp.y+r.Hp.h*.82,'12.4K / 18.6K',Math.min(36,a.root.w/S/7.8),'#14212b','middle',700));}
    for(const [key,col,fill] of [['Health','#54ba42',.75],['Readiness','#3ec8e2',.62]]){els.push(box(r[key],'#263239','none',1,6*S));els.push(box(rect(r[key].x+3*S,r[key].y+3*S,(r[key].w-6*S)*fill,r[key].h-6*S),col,'none',1,3*S));}
    for(let i=0;i<3;i++){const sz=Math.min(r.EffectRow.h,34*S),x=r.EffectRow.x+i*(sz+6*S);els.push(box(rect(x,r.EffectRow.y,sz,sz),'#3e5d79','#dceaf5',1,5*S));els.push(text(x+sz/2,r.EffectRow.y+sz*.75,String(i+1),20,'#fff','middle'));}
    if(a.target){const r=a.pieces.Target;els.push(`<path d="M${n(r.x)} ${n(r.y)} L${n(right(r))} ${n(r.y)} L${n(r.x+r.w/2)} ${n(bottom(r))} Z" fill="#e74d64" stroke="white" stroke-width="${3*S}"/>`);}
    if(debug){els.push(box(a.hull,'none','#8461b8',2*S,0,'stroke-dasharray="6 4"'));els.push(text(a.foot.x,a.foot.y+20*S,a.id==='hero'?'Г':a.id==='boss'?'Б':a.id,20,'#2c4b59','middle',700));}
  }
  if(debug)for(const f of L.failures)if(f.intersection?.w>0&&f.intersection?.h>0)els.push(box(f.intersection,'#e8464655','#d53232',2*S));
  els.push(box(rect(0,p.top,W,H),'none','#44bfa3',3*S));
  if(p.top>40)els.push(text(W/2,Math.min(p.top-12*S,38*S),`${p.w}×${p.h} · ${L.state.title}`,27,'#fff','middle',700));
  if(p.top>90)els.push(text(W/2,78*S,compact?'КОМПАКТНЫЙ HUD · ФОН УСЛОВНЫЙ':'ТЕХНИЧЕСКИЙ МАКЕТ · ФОН УСЛОВНЫЙ',20,'#bcd3de','middle'));
  if(p.bot>30)els.push(text(W/2,p.h-14*S,p.note,18,'#c9dae5','middle'));
  return `<svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" width="${W}" height="${p.h}" viewBox="0 0 ${W} ${p.h}"><defs>${defs.join('')}</defs>${els.join('')}</svg>`;
}
async function saveSvg(name,svg){fs.writeFileSync(path.join(out,name+'.svg'),linkedSvg(svg));await sharp(Buffer.from(svg)).png().toFile(path.join(out,name+'.png'));}
async function board(name,items,cols,width=1800){
  const margin=24,head=110,cellW=(width-margin*(cols+1))/cols,cellH=cellW*2.18+76,rows=Math.ceil(items.length/cols),height=Math.ceil(head+rows*cellH+margin);
  const defs=[],els=[`<rect width="100%" height="100%" fill="#14283b"/>`,`<text x="24" y="45" font-family="Arial" font-size="32" fill="white">R15 · ${compact?'компактный HUD · уточнённая геометрия':'диагностика исходной геометрии'}</text>`,`<text x="24" y="82" font-family="Arial" font-size="22" fill="#b9d4df">Реальные спрайты · условная земля · ${compact?'имя и числовое HP в попапе':'сохранённые размеры HUD'} · не кадры Unity</text>`];
  for(let i=0;i<items.length;i++){const it=items[i],x=margin+(i%cols)*(cellW+margin),y=head+Math.floor(i/cols)*cellH;const png=fs.readFileSync(path.join(out,it.file+'.png'));linkedImages.set(sha(png),xml(it.file+'.png'));els.push(`<text x="${x}" y="${y+25}" font-family="Arial" font-size="22" fill="white">${xml(it.label)}</text><image href="data:image/png;base64,${png.toString('base64')}" x="${x}" y="${y+40}" width="${cellW}" height="${cellH-60}" preserveAspectRatio="xMidYMin meet"/>`);}
  await saveSvg(name,`<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}">${els.join('')}</svg>`);
}
async function main(){
  await source('atlas',files.atlas);await source('hob',files.hob);await source('boss',files.boss);await source('lower',files.lower);
  if(process.argv.includes('--link-existing')){
    for(const f of fs.readdirSync(out).filter(f=>f.endsWith('.png')))linkedImages.set(sha(fs.readFileSync(path.join(out,f))),xml(f));
    for(const f of fs.readdirSync(out).filter(f=>f.endsWith('.svg')))fs.writeFileSync(path.join(out,f),linkedSvg(fs.readFileSync(path.join(out,f),'utf8')));
    console.log('Existing SVGs now reference source files; rendered PNGs are unchanged.');return;
  }
  const meta=read(files.atlas+'.meta').toString();
  for(const kind of ['hero','goblin','guard','archer']){const r=meta.match(new RegExp('name: '+kind+'\\s+rect:\\s+serializedVersion: \\d+\\s+x: ([\\d.]+)\\s+y: ([\\d.]+)\\s+width: ([\\d.]+)\\s+height: ([\\d.]+)'));if(!r)throw Error('Missing atlas rect '+kind);const [x,y,w,h]=r.slice(1).map(Number);await alphaBounds(kind,'atlas',rect(Math.round(x),Math.round(images.atlas.h-y-h),Math.round(w),Math.round(h)));}
  await alphaBounds('hob','hob',rect(0,0,1024,1024));await alphaBounds('boss','boss',rect(0,0,1024,1024));
  const results=[],basicItems=[],specialItems=[];
  for(const p of profiles){
    for(const state of states){const targets=state.id==='boss'?[null]:state.slots;for(const target of targets){const L=layout(p,state,target);results.push({profile:p.id,state:state.id,target,checks:L.checks.length,failures:L.failures,geometry:L.geometry});}}
    if(!p.id.endsWith('_safe'))continue;
    for(const state of states){if(state.id.startsWith('death_')&&!['death_2','death_5'].includes(state.id))continue;
      const target=state.slots.includes(4)?4:state.slots[0],L=layout(p,state,target),name=`${prefix}Proof_${p.id}_${state.id}`;
      await saveSvg(name,render(L,false));
      if(['6','boss','wide'].includes(state.id)){await saveSvg(name+'_overlay',render(L,true));specialItems.push({file:name+'_overlay',label:`${p.w}×${p.h} · ${state.title}`});}
      if(/^\d$/.test(state.id))basicItems.push({file:name,label:`${p.w}×${p.h} · ${state.title}`});
    }
  }
  // Diagnostic floor master and mathematically defined cover crops. Not final artwork.
  const master=2560,groundStart=1024;
  const cropResults=[];
  for(const p of profiles){const H=p.h-p.top-p.bot, destH=p.top+.475*H,scale=Math.max(p.w/master,destH/master),sx=(master-p.w/scale)/2,sy=master-destH/scale;const floorTop=(groundStart-sy)*scale;
    const zone=rect(.06*p.w,p.top+.28*H,.91*p.w,(compact?.195:.19)*H),ok=zone.y>=floorTop&&bottom(zone)<=destH+.01;
    cropResults.push({profile:p.id,sourceCrop:rect(sx,sy,p.w/scale,destH/scale),scale,groundTopScreen:floorTop,requiredGround:zone,ok});
  }
  const maskSvg=`<svg xmlns="http://www.w3.org/2000/svg" width="2560" height="2560"><rect width="2560" height="2560" fill="#b8d7d5"/><rect y="1024" width="2560" height="1536" fill="#d4c291"/><text x="1280" y="300" text-anchor="middle" font-family="Arial" font-size="64" fill="#314b64">R15 · МАСКА, НЕ ФИНАЛЬНЫЙ ФОН</text><text x="1280" y="900" text-anchor="middle" font-family="Arial" font-size="48" fill="#314b64">Дальний декор — только выше этой границы</text><text x="1280" y="1500" text-anchor="middle" font-family="Arial" font-size="58" fill="#5f5942">СПЛОШНАЯ ЗЕМЛЯ БЕЗ ДЕКОРА</text><text x="1280" y="1600" text-anchor="middle" font-family="Arial" font-size="40" fill="#5f5942">Никаких камней, кустов, ступеней и нарисованных теней</text></svg>`;
  await saveSvg('Ground_Master_Mask',maskSvg);
  await board(prefix+'Overview_1-6',basicItems,6,2400);
  await board(prefix+'Overview_Diagnostics',specialItems,3,1800);
  if(compact){
    await board('Compact_Review_Six_Boss',[
      {file:'Compact_Proof_1206x2622_safe_6',label:'1206×2622 · шесть врагов'},
      {file:'Compact_Proof_1080x1920_safe_6',label:'1080×1920 · шесть врагов'},
      {file:'Compact_Proof_1206x2622_safe_boss',label:'1206×2622 · босс'},
      {file:'Compact_Proof_1080x1920_safe_boss',label:'1080×1920 · босс'},
    ],4,2000);
    await board('Compact_Review_Death',[
      {file:'Compact_Proof_1206x2622_safe_death_2',label:'1206×2622 · место 2 пусто'},
      {file:'Compact_Proof_1206x2622_safe_death_5',label:'1206×2622 · место 5 пусто'},
      {file:'Compact_Proof_1080x1920_safe_death_2',label:'1080×1920 · место 2 пусто'},
      {file:'Compact_Proof_1080x1920_safe_death_5',label:'1080×1920 · место 5 пусто'},
    ],4,2000);
  }
  const byCheck={};for(const r of results)for(const f of r.failures)byCheck[f.name]=(byCheck[f.name]||0)+1;
  const evidence={schema:2,mode:compact?'owner-approved compact HUD direction':'original HUD diagnosis',method:'Offline SVG geometry with original PNG image references; sharp rasterizes diagrams. No Unity.',sourceHashes:Object.fromEntries(Object.entries(files).map(([k,p])=>[k,{path:p,sha256:sha(read(p))}])),profiles,sprites,hudPrefab:Object.fromEntries(['ActorHud','Name','Hp','Health','Readiness','Target','EffectRow','Effects'].map(k=>[k,hudPrefab[k]])),touchUnits:'Design unit = safe width / 360; NOT verified device dp or Canvas units.',results,summary:{scenarios:results.length,assertions:results.reduce((a,r)=>a+r.checks,0),failures:results.reduce((a,r)=>a+r.failures.length,0),failureTypes:byCheck},cropResults,limits:['No actual device Safe Area provided.','No TextMeshPro line-break or runtime hit-testing verification.',compact?'Compact HUD dimensions are a R17 design proposal, not current runtime.':'Full saved ActorHud dimensions retained; collisions are findings, not passes.','Lower window is an unmodified contained reference crop, not reconstructed current runtime UI.','Ground proof validates a flat mask, not final painted artwork.','Motion allowance is a design reservation, not an R18 animation measurement.']};
  fs.writeFileSync(path.join(out,prefix+'Geometry_Evidence.json'),JSON.stringify(evidence,null,2));
  console.log(JSON.stringify({summary:evidence.summary,crop:cropResults.map(r=>({profile:r.profile,ok:r.ok})),sprites:Object.fromEntries(Object.entries(sprites).map(([k,v])=>[k,{bounds:v.alpha,aspect:n(v.aspect)}]))},null,2));
}
main().catch(e=>{console.error(e);process.exitCode=1;});
