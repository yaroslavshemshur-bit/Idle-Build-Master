// Offline vector layout options, using exact R15 placement and original raster sprites.
const fs=require('fs'),path=require('path'),Module=require('module');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const dir=__dirname,out=path.join(dir,'R17_Options'),repo=path.resolve(dir,'../../../..');
const e=JSON.parse(fs.readFileSync(path.join(dir,'../R15/Compact_Geometry_Evidence.json')));
let code=fs.readFileSync(path.join(dir,'../R15/build_geometry_proof.cjs'),'utf8');code=code.slice(0,code.lastIndexOf('main().catch('))+'module.exports={layout,profiles,states,sprites};';
const m=new Module(path.join(dir,'r17_virtual.cjs'),module);m.filename=path.join(dir,'r17_virtual.cjs');m.paths=module.paths;m._compile(code,m.filename);const api=m.exports;Object.assign(api.sprites,e.sprites);
const esc=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;');
const box=(x,y,w,h,c,r=12,stroke='#18212f',sw=3)=>`<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" fill="${c}" stroke="${stroke}" stroke-width="${sw}"/>`;
const text=(x,y,t,size=22,c='white')=>`<text x="${x}" y="${y}" text-anchor="middle" font-family="Arial" font-weight="bold" font-size="${size}" fill="${c}">${esc(t)}</text>`;
const img=(b,x,y,w,h)=>`<image href="data:image/png;base64,${b.toString('base64')}" x="${x}" y="${y}" width="${w}" height="${h}"/>`;
function icon(kind,x,y,size){let inner='';
 if(kind==='settings')inner='<path d="M40 5H60L64 20L76 27L90 23L100 40L89 51L89 64L100 76L90 93L75 88L63 95L60 108H40L36 94L24 87L10 92L0 75L11 63V50L0 39L10 22L25 27L37 20Z" fill="#aeb9ca" stroke="#151d2e" stroke-width="5"/><circle cx="50" cy="56" r="19" fill="#39435c" stroke="#151d2e" stroke-width="5"/>';
 if(kind==='collection')inner='<rect x="14" y="12" width="70" height="85" rx="9" fill="#8d70c4" stroke="#1b1d32" stroke-width="6"/><path d="M28 15V95" stroke="#e4d1ff" stroke-width="6"/><path d="M57 31L63 45L78 47L67 58L70 74L57 66L44 74L47 58L36 47L51 45Z" fill="#e2ca79" stroke="#423146" stroke-width="3"/>';
 if(kind==='world')inner='<path d="M5 20L34 10L67 21L94 12V90L66 99L34 88L5 98Z" fill="#ddc395" stroke="#232638" stroke-width="6"/><path d="M34 11V86M67 21V98" stroke="#ab8e61" stroke-width="4"/><path d="M54 29L70 59H61L76 77H40L50 59H42Z" fill="#4f8957" stroke="#354b38" stroke-width="3"/>';
 if(kind==='auto')inner='<path d="M10 20L46 55L10 90ZM51 20L87 55L51 90Z" fill="#fff1ae" stroke="#412f20" stroke-width="6" stroke-linejoin="round"/>';
 return `<g transform="translate(${x} ${y}) scale(${size/110})">${inner}</g>`;}
async function main(){fs.mkdirSync(out,{recursive:true});const sprites={};
 for(const [id,s]of Object.entries(e.sprites)){const a=s.alpha,src=path.join(repo,e.sourceHashes[s.imgId].path);sprites[id]=await sharp(src).extract({left:a.x,top:a.y,width:a.w,height:a.h}).png().toBuffer();}
 const bg=fs.readFileSync(path.join(dir,'Revision04/background.png'));
 const plaque=await sharp(path.join(repo,'MAterials/UI Screens/Chibi RPG Battle Stats Interface.png')).extract({left:14,top:24,width:264,height:124}).png().toBuffer();
 const p=api.profiles[0],H=p.h-p.top-p.bot,W=p.w;
 for(const stateId of ['6','boss'])for(const variant of ['A','B']){
 const L=api.layout(p,api.states.find(s=>s.id===stateId),4),height=Math.ceil(L.panelY),k=Math.max(W/1254,height/1254),x=(W-1254*k)/2,y=height-1254*k;
 let svg=`<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${height}" viewBox="0 0 ${W} ${height}"><defs><linearGradient id="blue" x2="0" y2="1"><stop stop-color="#3c4c70"/><stop offset="1" stop-color="#242c44"/></linearGradient></defs>`;
 svg+=img(bg,x,y,1254*k,1254*k);
 svg+=img(plaque,.02*W,p.top+.020*H,.30*W,.055*H);
 const sx=.35*W,sy=p.top+.022*H,sw=.30*W,sh=.055*H;
 svg+=box(sx,sy,sw,sh,'#24445dd9',24,'#20384e',2)+text(sx+sw/2,sy+sh*(variant==='A'?.40:.62),'Этап 6 / 10',34);
 if(variant==='A')for(let i=0;i<10;i++)svg+=`<circle cx="${sx+30+i*33}" cy="${sy+sh*.76}" r="9" fill="${i<6?'#79c54a':'#48738b'}" stroke="#172e40" stroke-width="3"/>`;
 svg+=box(0,p.top+.080*H,.40*W,.071*H,'#24445de8',22,'none',0)+text(.20*W,p.top+.108*H,'EXP 12.4K',37)+text(.20*W,p.top+.137*H,'Множитель ×2',28);
 const labels=['Настройки','Коллекции','Мир','Авто'],kinds=['settings','collection','world','auto'];
 for(let i=0;i<4;i++){const bx=.86*W,by=p.top+[.005,.059,.112,.166][i]*H,bw=.116*W,bh=.052*H;
 svg+=box(bx,by,bw,bh,i===3?'#e9b73d':'url(#blue)',21,'#161e30',4);
 const size=variant==='A'?65:83;svg+=icon(kinds[i],bx+(bw-size)/2,by+(variant==='A'?7:9),size);
 if(variant==='A')svg+=text(bx+bw/2,by+bh-13,labels[i],i===3?22:20);
 if(i===3){svg+=box(bx+24,by+bh-44,bw-48,24,'#316d38',10,'#183c22',2)+text(bx+bw/2,by+bh-27,'ВКЛ',18);if(variant==='A')svg=svg.replace(text(bx+bw/2,by+bh-13,'Авто',22),'');}
 if(i===1)svg+=`<circle cx="${bx+bw-8}" cy="${by+8}" r="14" fill="#e74c45" stroke="white" stroke-width="3"/>`;
 }
 if(stateId==='boss'){const bx=.43*W,by=p.top+.155*H;svg+=box(bx,by,.37*W,.035*H,'#263953ed',16)+text(bx+.185*W,by+32,'Укрепление · 2 / 5',26)+box(bx+28,by+47,.37*W-56,13,'#172337',6)+box(bx+31,by+50,(.37*W-62)*.4,7,'#e7b64e',3,'none',0);}
 for(const a of L.actors){const b=a.body;svg+=`<ellipse cx="${a.foot.x}" cy="${a.foot.y}" rx="${b.w*.36}" ry="5" fill="#766044" opacity=".25"/>`+img(sprites[a.kind],b.x,b.y,b.w,b.h);
 const r=a.pieces;for(const [name,col,f]of [['Health','#69cb39',.76],['Readiness','#f5cf49',.60]]){const q=r[name],radius=name==='Health'?8:variant==='A'?5:0;svg+=box(q.x,q.y,q.w,q.h,'#283329',radius,'#111a19',2)+box(q.x+3,q.y+3,(q.w-6)*f,q.h-6,col,Math.max(0,radius-3),'none',0);}
 for(let i=0;i<3;i++){const q=r.EffectRow,xx=q.x+i*38;svg+=box(xx,q.y,29,22,['#43679b','#528949','#a8773b'][i],4,'#263347',1)+text(xx+14,q.y+17,['◆','+','ϟ'][i],17);}
 if(a.target){const q=r.Target;svg+=`<path d="M${q.x} ${q.y}h23l-11.5 23Z" fill="#ed536b" stroke="white" stroke-width="3"/>`;}}
 svg+=`</svg>`;fs.writeFileSync(path.join(out,`${variant}_${stateId}.svg`),svg);await sharp(Buffer.from(svg)).png().toFile(path.join(out,`${variant}_${stateId}.png`));}
 for(const st of ['6','boss']){let svg=`<svg xmlns="http://www.w3.org/2000/svg" width="1500" height="930"><rect width="100%" height="100%" fill="#192a3d"/>`+text(750,38,st==='6'?'R17 · шесть врагов · варианты А / Б':'R17 · босс · варианты А / Б',28)+text(750,72,'Офлайн-макет · R15 и Revision04 сохранены · нижнее окно за границей кадра',20,'#bfd3e1');
 for(const [i,v]of ['A','B'].entries()){svg+=text(385+i*730,110,v==='A'?'А · подписи, округлая автоатака':'Б · иконки, прямой край автоатаки',23)+img(fs.readFileSync(path.join(out,`${v}_${st}.png`)),20+i*730,130,720,771);}
 await sharp(Buffer.from(svg+'</svg>')).png().toFile(path.join(out,`Compare_${st}.png`));}
}
main().catch(e=>{console.error(e);process.exitCode=1});
