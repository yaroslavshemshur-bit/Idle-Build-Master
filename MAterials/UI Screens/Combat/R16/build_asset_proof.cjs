/* Asset-only proof. Loads accepted R15 functions without running its main or writing R15.
   Replaces only the three flat backdrop rectangles in rendered diagrams. */
const fs=require('fs'),path=require('path'),Module=require('module'),crypto=require('crypto');
const sharp=require(process.env.SHARP_MODULE||'C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const dir=__dirname,checks=path.join(dir,'Checks'),r15=path.join(dir,'../R15'),repo=path.resolve(dir,'../../../..');
const hash=b=>crypto.createHash('sha256').update(b).digest('hex');
const baselineFile=path.join(r15,'build_geometry_proof.cjs'),baselineBytes=fs.readFileSync(baselineFile),e=JSON.parse(fs.readFileSync(path.join(r15,'Compact_Geometry_Evidence.json')));
let code=baselineBytes.toString();const tail=code.lastIndexOf('main().catch(');if(tail<0)throw Error('Unexpected R15 script shape.');
code=code.slice(0,tail)+'module.exports={source,layout,render,profiles,states,files,images,sprites};';
// Virtual module lives at the same folder depth as R15: all original read paths stay valid.
const mod=new Module(path.join(dir,'r15_geometry_readonly.cjs'),module);mod.filename=path.join(dir,'r15_geometry_readonly.cjs');mod.paths=module.paths;mod._compile(code,mod.filename);
const api=mod.exports;
const assetRel='MAterials/UI Screens/Combat/R16/Candidate/GreenFields_B_master_2560.png';
async function main(){
 fs.mkdirSync(checks,{recursive:true});
 const sourceChecks=[];
 for(const s of Object.values(e.sourceHashes)){const bytes=fs.readFileSync(path.join(repo,s.path)),exact=hash(bytes)===s.sha256,lfOnly=s.path.endsWith('.prefab')&&hash(bytes.toString().replace(/\r\n/g,'\n'))===s.sha256;if(!exact&&!lfOnly)throw Error('R15 source content changed: '+s.path);sourceChecks.push({path:s.path,exactHash:exact,checkoutCRLFOnly:!exact&&lfOnly});}
 for(const key of ['atlas','hob','boss','lower'])await api.source(key,api.files[key]);
 Object.assign(api.sprites,e.sprites);await api.source('r16_background',assetRel);
 const asset=api.images.r16_background,output=[],results=[];
 const stateIds=['1','6','boss','death_2','wide'];
 for(const p of api.profiles)for(const id of stateIds){
  const state=api.states.find(s=>s.id===id),target=state.slots.includes(4)?4:state.slots[0];const L=api.layout(p,state,target);
  const prior=e.results.find(r=>r.profile===p.id&&r.state===id&&r.target===(target??null));
  if(!prior||JSON.stringify(prior.geometry)!==JSON.stringify(L.geometry))throw Error('Geometry differs from accepted R15: '+p.id+'/'+id);
  const h=p.top+.475*(p.h-p.top-p.bot),k=Math.max(p.w/asset.w,h/asset.h),x=(p.w-asset.w*k)/2,y=h-asset.h*k;
  for(const overlay of [false,true]){
   let svg=api.render(L,overlay),removed=0;
   svg=svg.replace(/<rect\b[^>]*fill="(#b8d7d5|#d4c291|#99b5a2)"[^>]*\/>/g,all=>{if(removed>=3)return all;removed++;return '';});if(removed!==3)throw Error('Background mismatch.');
   const bg=`<svg x="0" y="0" width="${p.w}" height="${h}" overflow="hidden"><use href="#im_r16_background" transform="translate(${x} ${y}) scale(${k})"/></svg>`;
   svg=svg.replace(/(<\/defs><rect\b[^>]*fill="#122337"[^>]*\/>)/,'$1'+bg);
   svg=svg.replace('КОМПАКТНЫЙ HUD · ФОН УСЛОВНЫЙ','R16 · КАНДИДАТ Б · НЕ КАДР UNITY');
   const file=`B_${p.id}_${id}${overlay?'_overlay':''}.png`;await sharp(Buffer.from(svg)).png().toFile(path.join(checks,file));output.push({profile:p.id,state:id,overlay,file});
  }
  const crop=e.cropResults.find(c=>c.profile===p.id),groundTop=(1024-crop.sourceCrop.y)*k;
  const groundPass=L.actors.every(a=>a.groundEnvelope.y>=groundTop&&a.groundEnvelope.y+a.groundEnvelope.h<=h);
  results.push({profile:p.id,state:id,acceptedGeometryEqual:true,geometry:L.geometry,assertions:L.checks.length,failures:L.failures,crop:crop.sourceCrop,noEmptyStrips:asset.w*k>=p.w-.001&&asset.h*k>=h-.001,groundEnvelopeWithinLower60Percent:groundPass});
 }
 async function board(name,items,cols){const W=2000,margin=24,head=110,cw=(W-(cols+1)*margin)/cols,ch=cw*2.18+60,H=Math.ceil(head+Math.ceil(items.length/cols)*ch+24),parts=[`<rect width="100%" height="100%" fill="#152b3e"/><text x="24" y="44" font-family="Arial" font-size="32" fill="white">R16 · Б · луг у рощи · кандидат мастера</text><text x="24" y="82" font-family="Arial" font-size="22" fill="#b9d4df">Реальные спрайты · неизменная геометрия R15 · синтетические Safe Area · не Unity</text>`];
  items.forEach((it,i)=>{const x=margin+i%cols*(cw+margin),y=head+Math.floor(i/cols)*ch,png=fs.readFileSync(path.join(checks,it.file));parts.push(`<text x="${x}" y="${y+25}" font-family="Arial" font-size="21" fill="white">${it.label}</text><image href="data:image/png;base64,${png.toString('base64')}" x="${x}" y="${y+38}" width="${cw}" height="${ch-50}" preserveAspectRatio="xMidYMin meet"/>`);});
  await sharp(Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}">${parts.join('')}</svg>`)).png().toFile(path.join(checks,name+'.png'));
 }
 const item=(profile,state,label,overlay=false)=>({...output.find(o=>o.profile===profile&&o.state===state&&o.overlay===overlay),label});
 await board('B_Review_Six_Boss',[item('1206x2622_safe','6','1206×2622 · 6 врагов'),item('1080x1920_safe','6','1080×1920 · 6 врагов'),item('1206x2622_safe','boss','1206×2622 · босс'),item('1080x1920_safe','boss','1080×1920 · босс')],4);
 await board('B_All_Profiles',api.profiles.map(p=>item(p.id,'6',p.id,true)),4);
 await board('B_One_Death_Wide',[item('1206x2622_safe','1','Один враг'),item('1080x1920_safe','death_2','Место 2 пусто'),item('1080x1920_stress','wide','Широкие враги · стресс')],3);
 const report={asset:assetRel,assetSha256:hash(fs.readFileSync(path.join(repo,assetRel))),r15ScriptSha256:hash(baselineBytes),sourceChecks,method:'Exact accepted R15 layout/render functions loaded read-only; only background placeholders replaced. No generative character changes.',results,summary:{layouts:results.length,renderedSheets:output.length,geometryFailures:results.reduce((s,r)=>s+r.failures.length,0),unchangedGeometry:results.every(r=>r.acceptedGeometryEqual),floorPasses:results.filter(r=>r.groundEnvelopeWithinLower60Percent).length,coveragePasses:results.filter(r=>r.noEmptyStrips).length},visualInspection:'Pending inspection of rendered sheets; object-free lower60 must be confirmed by visual review, not geometry alone.',limits:['Synthetic Safe Area only.','No Unity, device or performance checks.','1254-to-2560 Lanczos3 upscale, not native 2560 detail.','HUD and lower window remain technical references from R15.','Original source images and R15 outputs were not modified.']};
 fs.writeFileSync(path.join(checks,'B_Asset_Evidence.json'),JSON.stringify(report,null,2));console.log(JSON.stringify(report.summary));
}
main().catch(err=>{console.error(err);process.exitCode=1;});
