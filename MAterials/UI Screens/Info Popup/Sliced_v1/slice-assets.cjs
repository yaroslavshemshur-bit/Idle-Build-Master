// Run with node; deterministic extraction, originals remain untouched.
const fs=require('fs'),path=require('path');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const src=path.join(__dirname,'../Clean/Buffs/CleanPopup.png');
const defs=[];
async function crop(x,y,w,h){return sharp(src).extract({left:x,top:y,width:w,height:h}).png().toBuffer();}
async function save(name,buf,border,notes){await sharp(buf).png().toFile(path.join(__dirname,name+'.png'));defs.push({name,borderLeftBottomRightTop:border,notes});}
async function cut(name,box,r,border){let b=await crop(...box);if(r){const [,,w,h]=box;let mask=Buffer.from(`<svg width="${w}" height="${h}"><rect width="${w}" height="${h}" rx="${r}" fill="white"/></svg>`);b=await sharp(b).composite([{input:mask,blend:'dest-in'}]).png().toBuffer();}await save(name,b,border,'Cropped from owner source; rounded alpha mask where needed.');}
(async()=>{
 if(fs.existsSync(path.join(__dirname,'BlueHeader.png')))
  await save('header_blue',await sharp(path.join(__dirname,'BlueHeader.png')).png().toBuffer(),[32,20,32,32],'Owner replacement, full alpha silhouette. Place cream body at y=107, overlapping header by 20 source pixels.');
 else await cut('header_blue',[0,0,711,110],0,[30,0,30,30]);
 // Rebuild an empty cream panel from untouched corners and clean edge samples.
 const W=711,H=688,L=32,R=32,T=36,B=32,Y=107;
 const parts=[];
 async function piece(x,y,w,h,left,top,width=w,height=h){parts.push({input:await sharp(await crop(x,y,w,h)).resize(width,height,{fit:'fill'}).png().toBuffer(),left,top});}
 await piece(300,200,32,32,0,0,W,H);
 await piece(0,Y,L,T,0,0);await piece(W-R,Y,R,T,W-R,0);
 await piece(0,795-B,L,B,0,H-B);await piece(W-R,795-B,R,B,W-R,H-B);
 await piece(300,Y,40,T,L,0,W-L-R,T);await piece(300,795-B,40,B,L,H-B,W-L-R,B);
 await piece(0,250,L,30,0,T,L,H-T-B);await piece(W-R,250,R,30,W-R,T,R,H-T-B);
 const panel=await sharp({create:{width:W,height:H,channels:4,background:'#00000000'}}).composite(parts).png().toBuffer();
 const cleanPanel=await sharp(panel).composite([{input:Buffer.from('<svg width="711" height="688"><rect width="711" height="688" rx="28" fill="white"/></svg>'),blend:'dest-in'}]).png().toBuffer();
 await save('panel_cream',cleanPanel,[32,32,32,36],'Empty center and edges reconstructed from clean source samples; review seams.');
 await cut('icon_socket',[40,143,205,185],18,[22,22,22,22]);
 // Remove baked divider by joining the two blank halves; divider is a separate sprite.
 const top=await crop(40,391,630,65),bottom=await crop(40,478,630,65);
 let rows=await sharp({create:{width:630,height:130,channels:4,background:'#00000000'}}).composite([{input:top,left:0,top:0},{input:bottom,left:0,top:65}]).png().toBuffer();
 rows=await sharp(rows).composite([{input:Buffer.from('<svg width="630" height="130"><rect width="630" height="130" rx="18" fill="white"/></svg>'),blend:'dest-in'}]).png().toBuffer();
 await save('parameters_panel',rows,[22,22,22,22],'Baked divider removed; reusable variable-height panel.');
 await cut('parameter_divider',[68,466,575,5],0,[0,0,0,0]);
 await cut('source_row',[31,563,647,79],20,[24,24,24,24]);
 await cut('button_gold',[129,656,451,108],28,[32,32,32,32]);
 for(const [file,name] of [['Close button.png','button_close'],['info icon.png','icon_info']]){await save(name,await sharp(path.join(__dirname,'../Clean/Buffs',file)).png().toBuffer(),[0,0,0,0],'Owner-provided separate element, unchanged.');}
 fs.writeFileSync(path.join(__dirname,'sprites.json'),JSON.stringify({status:'Draft for owner review; not imported into Unity',sprites:defs},null,2));
 const layers=[];let i=0;
 for(const d of defs){const col=i%3,row=Math.floor(i/3),x=col*440,y=row*310;const b=await sharp(path.join(__dirname,d.name+'.png')).resize({width:400,height:250,fit:'inside',withoutEnlargement:true}).png().toBuffer();layers.push({input:b,left:x+20,top:y+45});layers.push({input:Buffer.from(`<svg width="430" height="35"><text x="20" y="25" font-size="22" fill="white">${d.name}</text></svg>`),left:x,top:y});i++;}
 await sharp({create:{width:1320,height:930,channels:4,background:'#394659'}}).composite(layers).png().toFile(path.join(__dirname,'Preview.png'));
})();
