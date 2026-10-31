// Reusable source assets + deterministic paper proof. Does not write Unity or historical evidence.
const fs=require('fs'),path=require('path'),crypto=require('crypto'),Module=require('module');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const dir=__dirname,repo=path.resolve(dir,'../../../..'),out=path.join(dir,'R17_Pack'),assets=path.join(out,'Assets'),paper=path.join(out,'Paper');
const owner=path.join(repo,'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/HeroScreen/Owner');
const e=JSON.parse(fs.readFileSync(path.join(dir,'../R15/Compact_Geometry_Evidence.json')));
let code=fs.readFileSync(path.join(dir,'../R15/build_geometry_proof.cjs'),'utf8');code=code.slice(0,code.lastIndexOf('main().catch('))+'module.exports={layout,profiles,states,sprites};';
const m=new Module(path.join(dir,'pack_virtual.cjs'),module);m.filename=path.join(dir,'pack_virtual.cjs');m.paths=module.paths;m._compile(code,m.filename);const api=m.exports;Object.assign(api.sprites,e.sprites);
const hash=b=>crypto.createHash('sha256').update(b).digest('hex');
const xml=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;');
const image=(b,x,y,w,h,fit='xMidYMid meet')=>`<image href="data:image/png;base64,${b.toString('base64')}" x="${x}" y="${y}" width="${w}" height="${h}" preserveAspectRatio="${fit}"/>`;
const text=(x,y,t,size=24,color='white',anchor='middle')=>`<text x="${x}" y="${y}" text-anchor="${anchor}" font-family="Arial" font-weight="bold" font-size="${size}" fill="${color}">${xml(t)}</text>`;
const rect=(x,y,w,h,fill,rx=0)=>`<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${rx}" fill="${fill}"/>`;
async function main(){fs.mkdirSync(assets,{recursive:true});fs.mkdirSync(paper,{recursive:true});const manifest=[],png={};
 async function add(id,src,trim=false,max=0){let b=fs.readFileSync(src),im=sharp(b);if(trim)im=im.trim({threshold:5});if(max)im=im.resize(max,max,{fit:'inside',withoutEnlargement:true});const dest=await im.png().toBuffer();fs.writeFileSync(path.join(assets,id+'.png'),dest);png[id]=dest;const meta=await sharp(dest).metadata();manifest.push({id,source:path.relative(repo,src).replaceAll('\\','/'),sourceSha256:hash(b),sha256:hash(dest),width:meta.width,height:meta.height,alpha:meta.hasAlpha,processing:trim?'trim transparent padding, uniform downsample':'lossless PNG re-encode, pixels preserved'});}
 const mapping={button_dark:'Hud_button.png',button_auto:'Yellow_Button.png',icon_settings:'Settings Icon.png',icon_collections:'Cards_Icon.png',icon_world:'Map_Icon_nav.png',panel_stage:'Stage_Back.png',panel_exp:'EXP_Back.png',icon_exp:'Exp_icon.png',bar_back:'Combat_Bar_Back.png',hp_fill:'Combat_HP_Fill.png',target:'Combat_Target.png',notification:'Red_Notification.png',effect_sword:'Effect_Sword.png',effect_shield:'Effect_Shield.png',effect_fire:'Effect_Fire.png',effect_holder:'Effect_Holder.png'};
 for(const[id,file]of Object.entries(mapping))await add(id,path.join(owner,file));
 await add('auto_on',path.join(out,'Sources/auto_on.png'),true,256);await add('auto_off',path.join(out,'Sources/auto_off.png'),true,256);
 async function vector(id,w,h,body,border){const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}">${body}</svg>`;fs.writeFileSync(path.join(assets,id+'.svg'),svg);const b=await sharp(Buffer.from(svg)).png().toBuffer();fs.writeFileSync(path.join(assets,id+'.png'),b);png[id]=b;manifest.push({id,source:'native UI vector primitive',width:w,height:h,sha256:hash(b),alpha:true,suggestedSliceBorder:border});}
 await vector('readiness_fill',256,20,'<defs><linearGradient id="g" x2="0" y2="1"><stop stop-color="#fff27b"/><stop offset="1" stop-color="#eabb25"/></linearGradient></defs>'+rect(0,0,256,20,'url(#g)',7),[7,7,7,7]);
 for(const full of [true,false])await vector(full?'dot_complete':'dot_pending',40,40,`<circle cx="20" cy="20" r="17" fill="${full?'#36df40':'#36536e'}" stroke="#102535" stroke-width="4"/>`+(full?'<path d="M10 15Q17 7 26 12" fill="none" stroke="#a4f888" stroke-width="3" stroke-linecap="round"/>':''));
 const sprites={};for(const[id,s]of Object.entries(e.sprites)){const a=s.alpha;sprites[id]=await sharp(path.join(repo,e.sourceHashes[s.imgId].path)).extract({left:a.x,top:a.y,width:a.w,height:a.h}).png().toBuffer();}
 const bg=fs.readFileSync(path.join(dir,'Revision04/Master/location_01_green_fields_2560.png'));
 const ref=path.join(dir,'R17_Generated/04_Auto_On.png'),rm=await sharp(ref).metadata();
 const lowerTop=Math.round(rm.height*.486),navTop=Math.round(rm.height*.916);
 const lower=await sharp(ref).extract({left:0,top:lowerTop,width:rm.width,height:navTop-lowerTop}).png().toBuffer();
 const nav=await sharp(ref).extract({left:0,top:navTop,width:rm.width,height:rm.height-navTop}).png().toBuffer();
 const plaque=await sharp(path.join(repo,'MAterials/UI Screens/Chibi RPG Battle Stats Interface.png')).extract({left:14,top:24,width:264,height:124}).png().toBuffer();
 const pic=(id,x,y,w,h,fit)=>image(png[id],x,y,w,h,fit);const reports=[];
 for(const p of api.profiles.filter(p=>p.id.endsWith('_safe')))for(const state of ['6','boss'])for(const on of [true,false]){
 const L=api.layout(p,api.states.find(s=>s.id===state),4),W=p.w,H=L.H,S=L.S,PH=L.panelY,k=Math.max(W/2560,PH/2560);
 let svg=`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${p.h}">`+rect(0,0,W,p.h,'#172439')+image(bg,(W-2560*k)/2,PH-2560*k,2560*k,2560*k);
 // The lower window and navigation are reference context, not regenerated or runtime evidence.
 const bottom=p.h-p.bot,navH=.095*H,ny=bottom-navH;svg+=rect(0,PH,W,ny-PH,'#e7d4bc')+image(lower,0,PH,W,ny-PH)+image(nav,0,ny,W,navH);
 svg+=image(plaque,.02*W,p.top+.020*H,.30*W,.055*H);
 const sx=.35*W,sy=p.top+.022*H,sw=.30*W,sh=.055*H;
 svg+=pic('panel_stage',sx,sy,sw,sh,'none')+text(sx+sw/2,sy+sh*.40,'Этап 6/10',32*S);
 for(let i=0;i<10;i++)svg+=pic(i<6?'dot_complete':'dot_pending',sx+sw*(.055+i*.09),sy+sh*.63,sw*.07,sw*.07);
 const ex=0,ey=p.top+.080*H,ew=.40*W,eh=.071*H;svg+=pic('panel_exp',ex,ey,ew,eh,'none')+pic('icon_exp',ex+16*S,ey+14*S,82*S,82*S)+text(ex+ew*.60,ey+eh*.40,'EXP 12.4K',36*S)+text(ex+ew*.5,ey+eh*.79,'Множитель ×2',27*S);
 for(let i=0;i<4;i++){const x=.86*W,y=p.top+[.005,.059,.112,.166][i]*H,w=.116*W,h=.052*H;svg+=pic(i===3?'button_auto':'button_dark',x,y,w,h,'none');const size=Math.min(w,h)*.67;svg+=pic(['icon_settings','icon_collections','icon_world',on?'auto_on':'auto_off'][i],x+(w-size)/2,y+(h-size)/2,size,size);if(i===1)svg+=pic('notification',x+w-19*S,y-4*S,27*S,27*S);}
 if(state==='boss'){const x=.43*W,y=p.top+.155*H,w=.37*W,h=.035*H;svg+=pic('panel_stage',x,y,w,h,'none')+text(x+w/2,y+31*S,'Укрепление · 2/5',25*S)+pic('bar_back',x+24*S,y+48*S,w-48*S,12*S,'none')+pic('readiness_fill',x+27*S,y+51*S,(w-54*S)*.4,6*S,'none');}
 for(const a of L.actors){const b=a.body;svg+=`<ellipse cx="${a.foot.x}" cy="${a.foot.y}" rx="${b.w*.36}" ry="${5*S}" fill="#66523a" opacity=".23"/>`+image(sprites[a.kind],b.x,b.y,b.w,b.h);
 for(const[name,id,f]of [['Health','hp_fill',.76],['Readiness','readiness_fill',.60]]){const q=a.pieces[name];svg+=pic('bar_back',q.x,q.y,q.w,q.h,'none')+pic(id,q.x+3*S,q.y+3*S,(q.w-6*S)*f,q.h-6*S,'none');}
 const r=a.pieces.EffectRow;for(let i=0;i<3;i++){const sz=22*S,x=r.x+i*30*S;svg+=pic('effect_holder',x,r.y,sz,sz)+pic(['effect_sword','effect_shield','effect_fire'][i],x+2*S,r.y+2*S,sz-4*S,sz-4*S);}
 if(a.target){const q=a.pieces.Target;svg+=pic('target',q.x,q.y,q.w,q.h);}}
 svg+='</svg>';const name=`${p.id}_${state}_${on?'on':'off'}`;fs.writeFileSync(path.join(paper,name+'.svg'),svg);await sharp(Buffer.from(svg)).png().toFile(path.join(paper,name+'.png'));
 const prev=e.results.find(r=>r.profile===p.id&&r.state===state&&r.target===(state==='boss'?null:4));
 reports.push({name,geometryEqual:JSON.stringify(prev.geometry)===JSON.stringify(L.geometry),geometryFailures:L.failures.length,stageDots:10,completedDots:6,auto:on?'green arrows':'red square',floorClear:L.actors.every(a=>a.groundEnvelope.y>=PH-2560*k+2560*.61*k)});}
 let sheet=`<svg xmlns="http://www.w3.org/2000/svg" width="1400" height="980">`+rect(0,0,1400,980,'#d5d6cf')+text(700,45,'R17 · отдельные ассеты · существующий стиль игры',30,'#233347');
 manifest.forEach((a,i)=>{const x=25+(i%5)*275,y=85+Math.floor(i/5)*175;sheet+=rect(x,y,255,155,'#9dabae',12)+pic(a.id,x+20,y+10,215,105)+text(x+127,y+140,a.id,18,'#182a3b');});
 await sharp(Buffer.from(sheet+'</svg>')).png().toFile(path.join(out,'Asset_Sheet.png'));
 fs.writeFileSync(path.join(out,'Manifest.json'),JSON.stringify({reference:'R17_Generated/04_Auto_On.png',assets:manifest,backgroundSha256:hash(bg),checks:reports,limits:['Offline paper assembly, not Unity.','Lower window and navigation are reference image fragments, not runtime captures.','Existing sprites and R15 body geometry reused.','Suggested slice borders require importer validation.']},null,2));console.log(JSON.stringify({assets:manifest.length,papers:reports.length,allGeometryEqual:reports.every(r=>r.geometryEqual),allFloorClear:reports.every(r=>r.floorClear)}));
}
main().catch(e=>{console.error(e);process.exitCode=1});
