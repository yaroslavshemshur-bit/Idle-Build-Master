// Draft comparison only. Reuses accepted R15 SVG geometry verbatim.
const fs=require('fs'),path=require('path');
const sharp=require(process.env.SHARP_MODULE||'C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const dir=__dirname,r16=path.dirname(dir),r15=path.join(r16,'../R15');
const profiles=[{id:'1206x2622_safe',w:1206,h:2622,t:180,b:102},{id:'1080x1920_safe',w:1080,h:1920,t:72,b:48}];
const variants=['A_Open_Fields','B_Meadow_Edge'];
async function main(){
 const items=[],metadata=[];
 for(const v of variants){
  const imgPath=path.join(r16,'Variants',v+'_source.png'),buf=fs.readFileSync(imgPath),m=await sharp(buf).metadata();
  metadata.push({variant:v,width:m.width,height:m.height,space:m.space,channels:m.channels,hasAlpha:m.hasAlpha,sourceUnscaled:true});
  for(const p of profiles){
   const source=path.join(r15,'Compact_Proof_'+p.id+'_6.svg'),height=p.t+.475*(p.h-p.t-p.b),k=Math.max(p.w/m.width,height/m.height);
   let svg=fs.readFileSync(source,'utf8');
   // Only three flat placeholder background rectangles are removed. Bodies/HUD/coordinates remain byte-for-byte.
   let removed=0;svg=svg.replace(/<rect\b[^>]*fill="(#b8d7d5|#d4c291|#99b5a2)"[^>]*\/>/g,all=>{if(removed>=3)return all;removed++;return '';});
   if(removed!==3)throw Error('Unexpected R15 background structure: '+removed);
   const bg=`<svg x="0" y="0" width="${p.w}" height="${height}" overflow="hidden"><image href="data:image/png;base64,${buf.toString('base64')}" x="${(p.w-m.width*k)/2}" y="${height-m.height*k}" width="${m.width*k}" height="${m.height*k}"/></svg>`;
   svg=svg.replace(/(<\/defs><rect\b[^>]*fill="#122337"[^>]*\/>)/,'$1'+bg);
   svg=svg.replace(/href="([^"#][^"]*)"/g,(all,ref)=>{if(ref.startsWith('data:'))return all;let resolved=path.resolve(r15,ref.replace(/&amp;/g,'&'));return 'href="data:image/png;base64,'+fs.readFileSync(resolved).toString('base64')+'"';});
   const output=v+'_'+p.id+'_six.png';await sharp(Buffer.from(svg)).png().toFile(path.join(dir,output));items.push({v,p,file:output});
  }
 }
 const W=2000,cell=470,gap=24,H=1250,parts=[`<rect width="100%" height="100%" fill="#152b3e"/><text x="24" y="42" font-family="Arial" font-size="30" fill="white">R16 · выбор направления · реальные спрайты R15</text><text x="24" y="78" font-family="Arial" font-size="22" fill="#b9d4df">Черновики 1254×1254 · bottom-center cover · геометрия не изменена · не Unity</text>`];
 items.forEach((it,i)=>{const x=24+i*(cell+gap),buf=fs.readFileSync(path.join(dir,it.file));parts.push(`<text x="${x}" y="116" font-family="Arial" font-size="21" fill="white">${it.v[0]} · ${it.p.w}×${it.p.h}</text><image href="data:image/png;base64,${buf.toString('base64')}" x="${x}" y="135" width="${cell}" height="1080" preserveAspectRatio="xMidYMin meet"/>`);});
 await sharp(Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}">${parts.join('')}</svg>`)).png().toFile(path.join(dir,'Directions_Comparison.png'));
 fs.writeFileSync(path.join(dir,'Draft_Metadata.json'),JSON.stringify({metadata,profiles,scope:'Draft six-enemy overlays only; final full acceptance not performed.'},null,2));console.log('4 preliminary overlays and comparison saved. No R15 files changed.');
}
main().catch(e=>{console.error(e);process.exitCode=1});
