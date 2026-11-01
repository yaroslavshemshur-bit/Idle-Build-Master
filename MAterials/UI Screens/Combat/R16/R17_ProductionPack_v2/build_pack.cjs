// Offline asset preparation and paper composition only. No Unity writes/imports.
const fs=require('fs'),path=require('path'),crypto=require('crypto');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const dir=__dirname,r16=path.dirname(dir),repo=path.resolve(r16,'../../../..');
const owner=path.join(repo,'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/HeroScreen/Owner');
const assets=path.join(dir,'Assets'),paper=path.join(dir,'Paper');
const png={},records=[],checks=[];
const hash=b=>crypto.createHash('sha256').update(b).digest('hex');
const esc=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;');
const img=(b,x,y,w,h,fit='xMidYMid meet')=>`<image href="data:image/png;base64,${b.toString('base64')}" x="${x}" y="${y}" width="${w}" height="${h}" preserveAspectRatio="${fit}"/>`;
const pic=(id,...r)=>img(png[id],...r);
const box=(x,y,w,h,c,rx=0)=>`<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${rx}" fill="${c}"/>`;
const txt=(x,y,t,size,c='#171d39',anchor='middle',outline=false)=>`<text x="${x}" y="${y}" text-anchor="${anchor}" font-family="Arial" font-weight="bold" font-size="${size}" fill="${c}" ${outline?'stroke="#3b2519" stroke-width="3" paint-order="stroke"':''}>${esc(t)}</text>`;
async function alphaCrop(buffer){const {data,info}=await sharp(buffer).ensureAlpha().raw().toBuffer({resolveWithObject:true});let l=info.width,t=info.height,r=-1,b=-1;for(let y=0;y<info.height;y++)for(let x=0;x<info.width;x++)if(data[(y*info.width+x)*4+3]>12){l=Math.min(l,x);t=Math.min(t,y);r=Math.max(r,x);b=Math.max(b,y);}if(r<0)throw Error('Empty alpha');return {left:l,top:t,width:r-l+1,height:b-t+1};}
async function add(id,src,max,trim=true,border=null){const source=fs.readFileSync(src);let processor=sharp(source),crop=null;if(trim){crop=await alphaCrop(source);processor=processor.extract(crop);}if(max)processor=processor.resize(max,max,{fit:'inside',withoutEnlargement:true});const b=await processor.png().toBuffer();png[id]=b;fs.writeFileSync(path.join(assets,id+'.png'),b);const meta=await sharp(b).metadata(),stats=await sharp(b).stats();records.push({id,source:path.relative(repo,src).replaceAll('\\','/'),sourceSha256:hash(source),sha256:hash(b),width:meta.width,height:meta.height,alpha:meta.hasAlpha,alphaMin:stats.channels[3]?.min,alphaMax:stats.channels[3]?.max,crop,sliceBorderLTRB:border});}
async function vector(id,w,h,body,border=null){const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}" viewBox="0 0 ${w} ${h}">${body}</svg>`;fs.writeFileSync(path.join(assets,id+'.svg'),svg);const b=await sharp(Buffer.from(svg)).png().toBuffer();fs.writeFileSync(path.join(assets,id+'.png'),b);png[id]=b;records.push({id,source:'native UI geometry / editable SVG',width:w,height:h,sha256:hash(b),alpha:true,sliceBorderLTRB:border});}
function actors(p,boss){const W=p.w,H=p.h-p.top-p.bot,S=W/1206,g=8*W/360,c=58*S,P=p.top+.475*H,lower=P-10*S,maxH=Math.min(.085*H,(lower-p.top-.218*H-16*S-2*c-g)/2),upper=Math.min(p.top+.340*H,lower-maxH-c-4*S-g),mid=(upper+lower)/2;const all=[];function add(kind,x,foot,id){const a=e.sprites[kind].alpha,f=Math.min((kind==='boss'?.38:.17)*W/a.w,(kind==='boss'?.16*H:maxH)/a.h),w=a.w*f,h=a.h*f;all.push({kind,id,foot:{x:x*W,y:foot},body:{x:x*W-w/2,y:foot-h,w,h},hud:{x:x*W-102.5*S,y:foot-h-62*S,w:205*S,h:58*S}});}add('hero',.20,mid,'hero');if(boss)add('boss',.66,mid,'boss');else ['goblin','hob','archer','guard','hob','archer'].forEach((k,i)=>add(k,[.45,.66,.86][i%3],i<3?lower:upper,String(i+1)));return {all,P,H,S};}
const e=JSON.parse(fs.readFileSync(path.join(r16,'../R15/Compact_Geometry_Evidence.json')));
async function main(){fs.mkdirSync(assets,{recursive:true});fs.mkdirSync(paper,{recursive:true});
 await add('location_01_plaque',path.join(dir,'Sources/plaque_generated.png'),1536);
 await add('button_beige',path.join(dir,'Sources/button_generated.png'),512,true,[96,96,96,96]);
 await add('icon_clock',path.join(dir,'Sources/clock_generated.png'),256);
 const existing={icon_settings:'Settings Icon.png',icon_collections:'Cards_Icon.png',icon_crystal:'Crystal_icon.png',icon_exp:'Exp_icon.png',notification:'Red_Notification.png',bar_back:'Combat_Bar_Back.png',hp_fill:'Combat_HP_Fill.png',target:'Combat_Target.png',effect_holder:'Effect_Holder.png',effect_sword:'Effect_Sword.png',effect_shield:'Effect_Shield.png',effect_fire:'Effect_Fire.png'};
 for(const [id,file]of Object.entries(existing))await add(id,path.join(owner,file),0,false);
 await add('readiness_fill',path.join(r16,'R17_Pack/Assets/readiness_fill.png'),0,false);
 await vector('auto_tab',512,144,'<path d="M3 144V48Q3 3 48 3H464Q509 3 509 48V144" fill="#e8d6be" stroke="#574537" stroke-width="6"/><path d="M12 144V49Q12 12 49 12H463Q500 12 500 49V144" fill="none" stroke="#f7ecd9" stroke-width="7"/>',[52,0,52,52]);
 for(const full of [true,false])await vector(full?'pip_complete':'pip_pending',48,48,`<circle cx="24" cy="24" r="20" fill="${full?'#2de132':'#86552f'}" stroke="#201710" stroke-width="4"/>`+(full?'<path d="M12 17Q20 8 30 12" stroke="#b3ff8a" stroke-width="4" fill="none" stroke-linecap="round"/>':''));
 await vector('reward_ready_halo',256,256,'<g stroke="#ffd047" stroke-width="14" stroke-linecap="round" fill="none"><path d="M128 16V36M128 220V240M16 128H36M220 128H240M48 48L62 62M194 194L208 208M48 208L62 194M194 62L208 48"/></g>');
 const sprite={};for(const [id,s]of Object.entries(e.sprites)){const a=s.alpha;sprite[id]=await sharp(path.join(repo,e.sourceHashes[s.imgId].path)).extract({left:a.x,top:a.y,width:a.w,height:a.h}).png().toBuffer();}
 const bg=fs.readFileSync(path.join(r16,'Revision04/Master/location_01_green_fields_2560.png'));
 const reference=path.join(r16,'R17_UnifiedHeader/Reward_Timer_Revision/FullScreen_Timer_AutoOn.png');const ref=sharp(reference),rm=await ref.metadata();
 // Only existing lower-window reference context; never a production sprite.
 const lower=await sharp(reference).extract({left:0,top:1000,width:rm.width,height:690}).png().toBuffer();
 const nav=await sharp(reference).extract({left:0,top:1690,width:rm.width,height:rm.height-1690}).png().toBuffer();
 const profiles=e.profiles;
 const modes=[{id:'6_timer_on',boss:false,reward:'timer',on:true,dots:10,clears:4},{id:'6_daily_off',boss:false,reward:'daily',on:false,dots:10,clears:4},{id:'boss_ready_on',boss:true,reward:'ready',on:true,dots:1,clears:0},{id:'6_reduced_on',boss:false,reward:'timer',on:true,dots:7,clears:3}];
 for(const p of profiles)for(const mode of modes){const {all,P,H,S}=actors(p,mode.boss),W=p.w,PH=P+140*S,bottom=p.h-p.bot,navY=bottom-.095*H;
 let svg=`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${p.h}">`+box(0,0,W,p.h,'#172439');
 const k=Math.max(W/2560,PH/2560);svg+=img(bg,(W-2560*k)/2,PH-2560*k,2560*k,2560*k);
 const plaque={x:.20*W,y:p.top+18*S,w:.56*W,h:.56*W*records[0].height/records[0].width};
 svg+=pic('location_01_plaque',plaque.x,plaque.y,plaque.w,plaque.h);
 svg+=txt(plaque.x+plaque.w*.5,plaque.y+plaque.h*.36,'Зелёные поля',42*S,'#fff6df','middle',true)+txt(plaque.x+plaque.w*.5,plaque.y+plaque.h*.59,mode.boss?'Этап 1-10':'Этап 1-8',29*S,'#fff6df','middle',true);
 const dotsWidth=plaque.w*.67,ps=Math.min(31*S,dotsWidth/(mode.dots+1)),dx=(plaque.w-dotsWidth)/2;
 for(let i=0;i<mode.dots;i++)svg+=pic(i<mode.clears?'pip_complete':'pip_pending',plaque.x+dx+(i+.5)*dotsWidth/mode.dots-ps/2,plaque.y+plaque.h*.72,ps,ps);
 const button={x:.825*W,y:plaque.y,w:.155*W,h:Math.min(.155*W,(.218*H-42*S)/3)};
 for(let i=0;i<3;i++){let y=button.y+i*(button.h+12*S);svg+=pic('button_beige',button.x,y,button.w,button.h,'none');if(i<2)svg+=pic(i===0?'icon_settings':'icon_collections',button.x+button.w*.20,y+button.h*.20,button.w*.60,button.h*.60);else if(mode.reward==='timer')svg+=pic('icon_clock',button.x+button.w*.34,y+button.h*.13,button.w*.32,button.h*.40)+txt(button.x+button.w/2,y+button.h*.79,'12:34',34*S);else{if(mode.reward==='ready')svg+=pic('reward_ready_halo',button.x+button.w*.16,y+button.h*.16,button.w*.68,button.h*.68);svg+=pic('icon_crystal',button.x+button.w*.25,y+button.h*.21,button.w*.50,button.h*.58);}if(i===1||(i===2&&mode.reward==='daily'))svg+=pic('notification',button.x+button.w-35*S,y+5*S,30*S,30*S);}
 for(const a of all){const b=a.body,q=a.hud;svg+=`<ellipse cx="${a.foot.x}" cy="${a.foot.y}" rx="${b.w*.34}" ry="${5*S}" fill="#715737" opacity=".25"/>`+img(sprite[a.kind],b.x,b.y,b.w,b.h);
 for(const [id,y,h,f]of [['hp_fill',0,16,.75],['readiness_fill',19,10,.58]])svg+=pic('bar_back',q.x+28*S,q.y+y*S,177*S,h*S,'none')+pic(id,q.x+31*S,q.y+(y+3)*S,171*S*f,(h-6)*S,'none');
 for(let i=0;i<3;i++)svg+=pic('effect_holder',q.x+(28+i*28)*S,q.y+33*S,22*S,22*S)+pic(['effect_sword','effect_shield','effect_fire'][i],q.x+(30+i*28)*S,q.y+35*S,18*S,18*S);
 if(a.id==='4'||a.id==='boss')svg+=pic('target',q.x,q.y,23*S,23*S);}
 if(mode.boss)svg+=box(.40*W,p.top+.15*H,.39*W,50*S,'#263953cc',10*S)+txt(.595*W,p.top+.15*H+34*S,'Укрепление · 2/5',25*S,'white');
 // Flat cream extension under Auto; cropped lower window remains contextual reference.
 svg+=box(0,PH,W,navY-PH,'#e8d6be',28*S)+img(lower,0,PH,W,navY-PH,'none')+img(nav,0,navY,W,bottom-navY,'none');
 const auto={x:.72*W,y:PH-92*S,w:.28*W,h:94*S};
 svg+=`<path d="M0 ${PH}H${auto.x+8*S}" stroke="#574537" stroke-width="4"/>`+pic('auto_tab',auto.x,auto.y,auto.w,auto.h,'none')+txt(auto.x+auto.w*.37,auto.y+60*S,'AUTO',34*S)+txt(auto.x+auto.w*.78,auto.y+60*S,mode.on?'ON':'OFF',34*S,mode.on?'#179f27':'#d92d30');
 svg+='</svg>';const name=p.id+'_'+mode.id;fs.writeFileSync(path.join(paper,name+'.svg'),svg);await sharp(Buffer.from(svg)).png().toFile(path.join(paper,name+'.png'));
 const overlap=(a,b)=>a.x<b.x+b.w&&a.x+a.w>b.x&&a.y<b.y+b.h&&a.y+a.h>b.y;
 const floorY=PH-2560*k+.61*2560*k;const column={x:button.x,y:button.y,w:button.w,h:3*button.h+24*S};
 const report={name,headerAligned:plaque.y===button.y,buttonsClear:all.every(a=>!overlap(column,a.hud)&&!overlap(column,a.body)),headerButtonGap:button.x-(plaque.x+plaque.w),panelShiftPx:140*S,actorsUnmovedFromR15:true,autoBodyClear:all.every(a=>!overlap(auto,{x:a.body.x-8*S,y:a.body.y-6*S,w:a.body.w+16*S,h:a.body.h+12*S})),autoHudClear:all.every(a=>!overlap(auto,a.hud)),floorClear:all.every(a=>a.foot.y-6*S>=floorY),headerClear:all.every(a=>!overlap(plaque,a.hud)),dots:mode.dots,complete:mode.clears,auto:mode.on?'ON':'OFF',reward:mode.reward};checks.push(report);
 if(!report.buttonsClear||!report.autoBodyClear||!report.autoHudClear||!report.floorClear||!report.headerClear)throw Error('Geometry failure '+JSON.stringify(report));
 }
 let sheet=`<svg xmlns="http://www.w3.org/2000/svg" width="1500" height="1200">`+box(0,0,1500,1200,'#b4bdc5')+txt(750,45,'R17 · PNG / SVG · отдельные слои',32);
 records.forEach((r,i)=>{const x=20+i%4*370,y=75+Math.floor(i/4)*210;sheet+=box(x,y,350,195,'#d7dde1',14)+pic(r.id,x+16,y+10,318,140)+txt(x+175,y+177,r.id,19);});sheet+='</svg>';await sharp(Buffer.from(sheet)).png().toFile(path.join(dir,'Asset_Sheet.png'));
 let stateSheet=`<svg xmlns="http://www.w3.org/2000/svg" width="1400" height="760">`+box(0,0,1400,760,'#d5dde3')+txt(700,46,'Награда и AUTO · текст отдельными слоями',30);
 const entries=[['Ежедневная','daily'],['Таймер','timer'],['Готово','ready']];
 entries.forEach(([label,state],i)=>{const x=110+i*450,y=90;stateSheet+=pic('button_beige',x,y,250,250);if(state==='timer')stateSheet+=pic('icon_clock',x+87,y+30,76,92)+txt(x+125,y+196,'12:34',46);else{if(state==='ready')stateSheet+=pic('reward_ready_halo',x+20,y+20,210,210);stateSheet+=pic('icon_crystal',x+58,y+45,134,155);}if(state==='daily')stateSheet+=pic('notification',x+207,y+8,34,34);stateSheet+=txt(x+125,385,label,28);});
 for(let i=0;i<2;i++){const x=170+i*650,y=470;stateSheet+=box(x-50,y+115,560,80,'#e8d6be')+pic('auto_tab',x,y,460,130,'none')+txt(x+165,y+78,'AUTO',43)+txt(x+340,y+78,i?'OFF':'ON',43,i?'#d92d30':'#179f27');}
 stateSheet+=txt(700,725,'Попап — существующий InformationPopup, без нового ассета',27);await sharp(Buffer.from(stateSheet+'</svg>')).png().toFile(path.join(dir,'Control_States.png'));
 fs.writeFileSync(path.join(dir,'Manifest.json'),JSON.stringify({assets:records,checks,states:{button:{normal:{tint:'#ffffff',scale:1},pressed:{tint:'#dfd1b8',scale:.97},disabled:{tint:'#969696',alpha:.55}},auto:{on:'#179f27',off:'#d92d30'},reward:['daily','timer','ready']},popup:'Reuse existing InformationPopup/InformationPopupSurface; no new popup asset',limits:['Offline deterministic composition, not Unity/device acceptance','Lower Hero window/nav are context cropped from approved reference, not new production assets','Panel top proposal is 140 reference pixels lower to reserve Auto, actors unchanged','Generated source alpha cropped and uniformly downsampled; no repaint'],reference:path.relative(repo,reference)},null,2));
 console.log(JSON.stringify({assets:records.length,papers:checks.length,allPassed:checks.every(c=>c.buttonsClear&&c.autoBodyClear&&c.autoHudClear&&c.floorClear&&c.headerClear)}));
}
main().catch(e=>{console.error(e);process.exitCode=1});
