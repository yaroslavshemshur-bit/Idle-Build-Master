// Deterministic flat-fill normalization and reusable UI extraction.
// Existing sources stay untouched. Run: node <this file>.
const fs=require('fs'),path=require('path'),crypto=require('crypto');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const root=path.resolve(__dirname,'..'),clean=path.join(root,'Clean/CombatParticipant_v1');
const out=path.join(__dirname,'Sprites');
fs.mkdirSync(out,{recursive:true});fs.mkdirSync(clean,{recursive:true});
const defs=[],buffers=new Map();
const svg=(w,h,body)=>Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${body}</svg>`);
const rect=(x,y,w,h,r,c)=>`<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${c}"/>`;
const colors={body:'#F4E4D1',border:'#E4CBB0',rowLight:'#F6E9D8',rowDark:'#EDDBC4',socket:'#DFC5A4',cream:'#F4E4D1',gold:'#FFE0AA',lavender:'#DCD5F7',track:'#303A44',green:'#36DE13',cyan:'#06C9F5',scroll:'#D3B998'};
async function save(name,w,h,body,border,role,source){
 const input=svg(w,h,body),buf=await sharp(input).png().toBuffer();
 fs.writeFileSync(path.join(out,name+'.png'),buf);buffers.set(name,buf);
 defs.push({name,file:`Sprites/${name}.png`,width:w,height:h,borderLeftBottomRightTop:border,role,source,method:'Geometry normalized to flat solid fills; no generated texture. Antialiasing only at edges.'});
}
const old='Sliced_v1/';
async function nine(name,w,h,tint){
 const d=defs.find(x=>x.name===name);let input=buffers.get(name);
 if(tint){const [r,g,b]=tint.match(/\w\w/g).map(x=>parseInt(x,16)/255);input=await sharp(input).linear([r,g,b,1],[0,0,0,0]).png().toBuffer();}
 const [l,bt,r,t]=d.borderLeftBottomRightTop;
 if(!l&&!bt&&!r&&!t)return sharp(input).resize(w,h,{fit:'fill'}).png().toBuffer();
 if(w<l+r||h<t+bt)throw Error(`Too small nine-slice ${name} ${w}x${h}`);
 const xs=[0,l,d.width-r],ys=[0,t,d.height-bt],sw=[l,d.width-l-r,r],sh=[t,d.height-t-bt,bt];
 const dx=[0,l,w-r],dy=[0,t,h-bt],dw=[l,w-l-r,r],dh=[t,h-t-bt,bt],parts=[];
 for(let y=0;y<3;y++)for(let x=0;x<3;x++)if(sw[x]&&sh[y]&&dw[x]&&dh[y])parts.push({input:await sharp(input).extract({left:xs[x],top:ys[y],width:sw[x],height:sh[y]}).resize(dw[x],dh[y],{fit:'fill'}).png().toBuffer(),left:dx[x],top:dy[y]});
 return sharp({create:{width:w,height:h,channels:4,background:'#00000000'}}).composite(parts).png().toBuffer();
}
async function assembly(lower){
 const layers=[],placements=[];
 async function add(name,x,y,w,h,tint){layers.push({input:await nine(name,w,h,tint),left:x,top:y});placements.push({sprite:name,x,y,width:w,height:h,tint:tint||'#FFFFFF'});}
 await add('header_blue_flat',26,80,804,147);
 await add('panel_cream_flat',26,190,804,1582);
 await add('scroll_track',808,214,12,1404,colors.scroll);
 await add('scroll_thumb',801,lower?1538:214,24,80);
 await add('button_gold_flat',177,1646,500,108);
 if(!lower){
  await add('card_surface',70,223,325,255,colors.socket);
  await add('card_surface',69,496,718,129,colors.cream);
  await add('progress_track',85,556,684,55);
  for(let i=0;i<4;i++)await add('card_surface',69+i*183,638,i===3?169:171,112,colors.cream);
  await table(69,838,718,406,7);
  await add('card_surface',69,1262,718,82,colors.lavender);
  await table(69,1430,718,195,3);
 }else{
  await add('card_surface',75,286,707,262,colors.gold);
  await add('progress_track',239,469,517,52);
  await add('card_surface',74,637,708,438,colors.rowDark);
  const rows=[[637,120],[776,160],[951,123]];
  for(let i=0;i<3;i++){
   await add('card_surface',190,rows[i][0],592,rows[i][1],colors.cream);
   await add('phase_disc',91,rows[i][0]+18,80,80,['#697C99','#009FFF','#FF174E'][i]);
  }
  await add('card_surface',75,1092,707,160,colors.lavender);
  await add('card_surface',75,1337,707,87,colors.cream);
  await add('card_surface',75,1508,707,110,colors.cream);
 }
 async function table(x,y,w,h,n){
  const items=[];
  for(let i=0;i<n;i++){const a=Math.round(i*h/n),b=Math.round((i+1)*h/n);items.push({input:await nine('pixel_white',w,b-a,i%2?colors.rowDark:colors.rowLight),left:0,top:a});}
  const mask=await nine('rounded_mask',w,h);
  let buf=await sharp({create:{width:w,height:h,channels:4,background:'#00000000'}}).composite(items).png().toBuffer();
  buf=await sharp(buf).composite([{input:mask,blend:'dest-in'},{input:await nine('rounded_frame',w,h,colors.border),left:0,top:0}]).png().toBuffer();
  layers.push({input:buf,left:x,top:y});placements.push({kind:'VerticalLayoutGroup+Mask',x,y,width:w,height:h,rows:n,rowSprite:'pixel_white',mask:'rounded_mask',frame:'rounded_frame',colors:[colors.rowLight,colors.rowDark]});
 }
 const result=await sharp({create:{width:852,height:1846,channels:4,background:'#00000000'}}).composite(layers).png().toBuffer();
 const file=lower?'Boss_Scrolled_Clean.png':'Boss_Top_Clean.png';fs.writeFileSync(path.join(clean,file),result);
 return {file:`../Clean/CombatParticipant_v1/${file}`,canvas:[852,1846],placements,buffer:result};
}
async function main(){
 await save('header_blue_flat',711,127,
  rect(0,0,711,127,27,'#17253E')+rect(3,3,705,121,25,'#1687F6')+rect(8,9,695,111,22,'#2C5FC3'),[32,20,32,32],
  'Blue header. Cream body overlaps by 20px at original scale.',old+'BlueHeader.png');
 await save('panel_cream_flat',256,256,
  rect(0,0,256,256,30,'#2F2A26')+rect(2,2,252,252,28,'#E5CCB1')+rect(14,14,228,228,20,colors.body),[32,32,32,32],
  'Opaque main body; flat fill replaces source patch seams and grain.',old+'panel_cream.png');
 await save('button_gold_flat',451,108,
  rect(0,0,451,108,28,'#36240D')+rect(3,3,445,102,26,'#FFF0A3')+rect(6,7,439,97,23,'#E9960A')+rect(9,9,433,87,21,'#FFCF26'),[32,32,32,32],
  'Single blank footer button; may also serve a short badge with suitable sizing.',old+'button_gold.png');
 await save('card_surface',128,96,rect(0,0,128,96,20,'#D6D6D6')+rect(3,3,122,90,17,'#FFFFFF'),[24,24,24,24],
  'One neutral card for portrait socket, attributes, phase, effect, hint and resistance rows. Tint via Image.color.',old+'parameters_panel.png; '+old+'icon_socket.png; Mockups/Info_Popup_Boss_Scrolled_v3.png');
 await save('rounded_mask',64,64,rect(0,0,64,64,20,'#FFFFFF'),[22,22,22,22],
  'White rounded stencil mask. Image Sliced + Mask, Show Mask Graphic=false. Also full white progress fill silhouette.', 'Rounded tables in Mockups/Info_Popup_Boss_Top_v3.png');
 // Compact capsule needs small borders to fit scrollbar width; separate from table mask.
 await save('scroll_track',12,48,rect(0,0,12,48,6,'#FFFFFF'),[6,6,6,6],
  'Single white capsule tinted tan; scrollbar track.', 'Mockups/Info_Popup_Boss_Scrolled_v3.png');
 await save('rounded_frame',64,64,`<path fill="#FFFFFF" fill-rule="evenodd" d="M20 0 H44 Q64 0 64 20 V44 Q64 64 44 64 H20 Q0 64 0 44 V20 Q0 0 20 0 Z M20 3 Q3 3 3 20 V44 Q3 61 20 61 H44 Q61 61 61 44 V20 Q61 3 44 3 Z"/>`,[22,22,22,22],
  'Optional table border, transparent center. Render above masked rows, raycast off.', 'Rounded tables in Mockups/Info_Popup_Boss_Top_v3.png');
 await save('pixel_white',4,4,rect(0,0,4,4,0,'#FFFFFF'),[0,0,0,0],
  'One opaque white rectangle for ALL alternating rows, separators and simple colored fills. Image.color supplies color.', 'Owner requested flat rectangular stat rows; no per-row duplicate sprites.');
 await save('progress_track',128,56,rect(0,0,128,56,19,'#111820')+rect(4,4,120,48,15,colors.track),[23,23,23,23],
  'Empty track for HP and phase progress. Full fill supplied dynamically using rounded_mask or a masked pixel_white.', 'Clean/CombatParticipant_v1/Sources/Top_imagegen.png; Scrolled_imagegen.png');
 await save('phase_disc',80,80,rect(0,0,80,80,40,'#909090')+rect(4,4,72,72,36,'#D4D4D4')+rect(8,8,64,64,32,'#FFFFFF'),[0,0,0,0],
  'One empty grayscale disc for all phase numbers. Image.color supplies normal/current/exposed state. Number TMP separate.', 'Clean/CombatParticipant_v1/Sources/Scrolled_imagegen.png');
 await save('scroll_thumb',24,80,rect(0,0,24,80,12,'#12509B')+rect(3,3,18,74,9,'#009FFF'),[10,12,10,12],
  'One draggable thumb, no duplicates for top/bottom states.', 'Clean/CombatParticipant_v1/Sources/Top_imagegen.png');
 // The tall track uses its own narrow capsule, never a 44px-minimum table mask.
 const top=await assembly(false),bottom=await assembly(true);
 const reused=[{name:'button_close',file:'../Sliced_v1/button_close.png',role:'Existing X button, reused unchanged; intentionally absent from blank templates.'},{name:'icon_info',file:'../Sliced_v1/icon_info.png',role:'Existing information symbol, reused unchanged; intentionally absent from blank templates.'}];
 const manifest={status:'Asset-only draft for owner visual approval. No Unity import or scene modifications.',generatedWith:'Built-in imagegen cleanup, then deterministic solid-fill normalization/rasterization with Sharp.',newSpriteCount:defs.length,reusedCount:reused.length,palette:colors,sprites:defs,reused,layouts:[top,bottom].map(({buffer,...x})=>x),unity:{textureType:'Sprite (2D and UI)',spriteMode:'Single',meshType:'Full Rect',pixelsPerUnit:100,mipmaps:false,filterMode:'Bilinear',wrapMode:'Clamp',compression:'None',alphaIsTransparency:true,maxTextureSize:2048}};
 fs.writeFileSync(path.join(__dirname,'sprites.json'),JSON.stringify(manifest,null,2));
 const all=[...defs,...reused],cols=3,cw=460,ch=240,layers=[];
 for(let i=0;i<all.length;i++){
  const d=all[i],x=(i%cols)*cw,y=Math.floor(i/cols)*ch;
  const file=path.join(__dirname,d.file);const meta=await sharp(file).metadata();
  const buf=await sharp(file).resize({width:420,height:165,fit:'inside',withoutEnlargement:false}).png().toBuffer();
  const m=await sharp(buf).metadata();layers.push({input:buf,left:x+Math.round((cw-m.width)/2),top:y+52});
  layers.push({input:svg(cw,48,`<text x="15" y="23" fill="white" font-family="Segoe UI" font-size="20">${d.name}${i>=defs.length?' [reuse]':''}</text><text x="15" y="44" fill="#BCCBDC" font-family="Segoe UI" font-size="15">${meta.width} x ${meta.height}${d.borderLeftBottomRightTop?' | border '+d.borderLeftBottomRightTop.join(','):''}</text>`),left:x,top:y});
 }
 await sharp({create:{width:cols*cw,height:Math.ceil(all.length/cols)*ch,channels:4,background:'#354356'}}).composite(layers).png().toFile(path.join(__dirname,'Preview_Sprites.png'));
 await sharp({create:{width:1744,height:1846,channels:4,background:'#354356'}}).composite([{input:top.buffer,left:0,top:0},{input:bottom.buffer,left:892,top:0}]).png().toFile(path.join(__dirname,'Preview_Clean_Layouts.png'));
 // Verify solid centers, alpha silhouette, generated dimensions and deduplication.
 const checks=[];const hashes=new Set();
 for(const d of defs){
  const buf=buffers.get(d.name),hash=crypto.createHash('sha256').update(buf).digest('hex');if(hashes.has(hash))throw Error('Duplicate '+d.name);hashes.add(hash);
  const {data,info}=await sharp(buf).ensureAlpha().raw().toBuffer({resolveWithObject:true});
  const i=(Math.floor(info.height/2)*info.width+Math.floor(info.width/2))*4;
  const center=[...data.subarray(i,i+4)];const expectTransparent=d.name==='rounded_frame';
  if(center[3] !== (expectTransparent?0:255))throw Error('Wrong center alpha '+d.name);
  const set=new Set();for(let y=Math.floor(info.height/2)-1;y<=Math.floor(info.height/2)+1;y++)for(let x=Math.floor(info.width/2)-1;x<=Math.floor(info.width/2)+1;x++){const j=(y*info.width+x)*4;set.add(data.subarray(j,j+4).toString('hex'));}
  if(set.size!==1)throw Error('Noisy center '+d.name);
  checks.push({name:d.name,width:info.width,height:info.height,center,centerUniform:true,sha256:hash});
 }
 fs.writeFileSync(path.join(__dirname,'verification.json'),JSON.stringify({passed:true,newSprites:checks,reusedOriginals:reused.map(r=>({file:r.file,sha256:crypto.createHash('sha256').update(fs.readFileSync(path.join(__dirname,r.file))).digest('hex')})),cleanCanvas:[852,1846]},null,2));
 console.log(JSON.stringify({sprites:defs.length,reused:reused.length,output:__dirname,clean,checks:'passed'}));
}
main().catch(e=>{console.error(e);process.exitCode=1;});
