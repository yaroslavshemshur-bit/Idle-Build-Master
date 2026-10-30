// Paper proof: actual sliced PNGs + project portraits/icons/fonts. No image generation.
const fs=require('fs'),path=require('path'),cp=require('child_process');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const base=__dirname,root=path.resolve(base,'../../../..');
const ui=path.join(root,'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI');
const owner=path.join(ui,'HeroScreen/Owner'),fonts=path.join(ui,'HeroScreen/Fonts');
const clean=path.join(base,'../Clean/CombatParticipant_v1'),out=path.join(base,'Paper_Proof');
fs.mkdirSync(out,{recursive:true});
const manifest=JSON.parse(fs.readFileSync(path.join(base,'sprites.json'))), audit=[];
const esc=s=>s.replace(/&/g,'&amp;').replace(/</g,'&lt;');
const svg=(w,h,b)=>Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}">${b}</svg>`);
async function nine(name,w,h,tint){
 const d=manifest.sprites.find(d=>d.name===name);let input=fs.readFileSync(path.join(base,d.file));
 if(tint){let c=tint.replace('#','').match(/../g).map(x=>parseInt(x,16)/255);input=await sharp(input).linear([...c,1],[0,0,0,0]).png().toBuffer();}
 const [l,b,r,t]=d.borderLeftBottomRightTop;
 if(!l&&!r&&!t&&!b)return sharp(input).resize(w,h,{fit:'fill'}).png().toBuffer();
 if(w<l+r||h<t+b)throw Error('9-slice too small '+name);
 const xs=[0,l,d.width-r],ys=[0,t,d.height-b],sw=[l,d.width-l-r,r],sh=[t,d.height-t-b,b],dx=[0,l,w-r],dy=[0,t,h-b],dw=[l,w-l-r,r],dh=[t,h-t-b,b],layers=[];
 for(let y=0;y<3;y++)for(let x=0;x<3;x++)if(sw[x]&&sh[y]&&dw[x]&&dh[y])layers.push({input:await sharp(input).extract({left:xs[x],top:ys[y],width:sw[x],height:sh[y]}).resize(dw[x],dh[y],{fit:'fill'}).png().toBuffer(),left:dx[x],top:dy[y]});
 return sharp({create:{width:w,height:h,channels:4,background:'#00000000'}}).composite(layers).png().toBuffer();
}
async function atlasIcon(name){
 const file=path.join(ui,'HeroScreen/CharactersAndIcons.png'),meta=fs.readFileSync(file+'.meta','utf8');
 const part=meta.split('      name: '+name+'\r\n')[1]||meta.split('      name: '+name+'\n')[1];
 if(!part)throw Error('Missing icon '+name);
 const vals={};for(const key of ['x','y','width','height'])vals[key]=parseFloat(part.match(new RegExp('        '+key+': ([0-9.]+)'))[1]);
 const m=await sharp(file).metadata();const left=Math.ceil(vals.x),top=Math.ceil(m.height-vals.y-vals.height),width=Math.floor(vals.width)-2,height=Math.floor(vals.height)-2;
 const cropped=await sharp(file).extract({left,top,width,height}).png().toBuffer();
 return sharp(cropped).trim({threshold:12}).png().toBuffer();
}
async function build(lower){
 const layers=[],boxes=[];
 const screen=lower?'Scrolled':'Top';
 async function txt(text,x,y,w,h,size=32,bold=false,align='left',color='#1D193E'){
  const fontfile=path.join(fonts,'NunitoSans-800.ttf');
  const font='Nunito Sans ExtraBold '+size;
  const buf=await sharp({text:{text:`<span foreground="${color}">${esc(text)}</span>`,font,fontfile,width:w,wrap:'word',align,dpi:72,rgba:true,spacing:2}}).png().toBuffer();
  const m=await sharp(buf).metadata();if(m.height>h||m.width>w)throw Error(`Overflow ${screen}: ${text}, ${m.width}x${m.height} vs ${w}x${h}`);
  let left=x;if(align==='center')left=x+Math.floor((w-m.width)/2);if(align==='right')left=x+w-m.width;
  layers.push({input:buf,left,top:y+Math.floor((h-m.height)/2)});boxes.push({text,box:[x,y,w,h],rendered:[m.width,m.height],font,size});
 }
 async function icon(file,x,y,w,h){
  const buf=await sharp(file).trim({threshold:8}).resize(w,h,{fit:'contain',background:'#00000000'}).png().toBuffer();layers.push({input:buf,left:x,top:y});
 }
 async function sprite(name,x,y,w,h,tint){layers.push({input:await nine(name,w,h,tint),left:x,top:y});}
 async function progress(x,y,w,h,fraction,color){
  // Fixed full-width rounded stencil, clipped rectangular fill: matches planned Unity mask hierarchy.
  const fill=await sharp({create:{width:w,height:h,channels:4,background:'#00000000'}}).composite([{input:await nine('pixel_white',Math.round(w*fraction),h,color),left:0,top:0}]).png().toBuffer();
  const mask=await nine('rounded_mask',w,h);layers.push({input:await sharp(fill).composite([{input:mask,blend:'dest-in'}]).png().toBuffer(),left:x,top:y});
 }
 const info=path.join(base,'../Sliced_v1/icon_info.png'),close=path.join(base,'../Sliced_v1/button_close.png');
 await icon(info,55,103,70,70);await txt('Участник боя',150,103,550,72,48,true,'left','#FFFFFF');await icon(close,731,102,75,75);
 await txt('Понятно',197,1664,460,68,48,true,'center');
 if(!lower){
  await icon(path.join(ui,'EnemyPortraits/portrait_goblin_chieftain.png'),80,226,305,246);
  await txt('Вождь гоблинов',416,231,373,72,37,true);
  await sprite('card_surface',416,320,180,56,'#FFCF26');await txt('Босс',426,326,160,44,34,true,'center');
  await icon(path.join(owner,'Combat_Target.png'),418,406,46,48);await txt('Текущая цель',478,407,304,48,31,true);
  await txt('Здоровье',88,504,260,42,32,true);await txt('18 420 / 23 820',390,504,374,42,33,true,'right');
  await progress(89,560,676,47,18420/23820,'#36DE13');
  const attrs=[['str','STR','109'],['vit','VIT','238'],['agi','AGI','64'],['dex','DEX','89']];
  for(let i=0;i<4;i++){const x=69+i*183;await icon(await atlasIcon(attrs[i][0]),x+10,660,62,64);await txt(attrs[i][1],x+77,648,85,36,26,true,'center');await txt(attrs[i][2],x+77,692,85,42,34,true,'center');}
  await txt('Боевые характеристики',70,775,717,52,40,true);
  const rows=[['Derived_Sword.png','Урон','49,5–267,5'],['Derived_Heart.png','Здоровье','23 820'],['Derived_Regen.png','Регенерация','24,8 / с'],['Derived_AttackSpeed.png','Скорость атаки','1,71 / с'],['Derived_Shield.png','Блок','649,5'],['Derived_Accuracy.png','Точность','189'],['Derived_Evasion.png','Уклонение','164']];
  for(let i=0;i<rows.length;i++){const y=838+i*58;await icon(path.join(owner,rows[i][0]),89,y+11,36,36);await txt(rows[i][1],144,y+6,390,46,31);await txt(rows[i][2],539,y+6,225,46,32,true,'right');}
  await icon(path.join(owner,'Derived_Shield.png'),91,1281,45,45);await txt('Блок ×5 · Укрепление',154,1278,610,49,34,true);
  await txt('Против вашего героя',70,1367,717,53,40,true);
  const compare=[['Derived_Accuracy.png','Ваш шанс попасть','75%'],['Derived_Sword.png','Шанс босса попасть','70%'],['Derived_Shield.png','Снижение урона блоком','86,7%']];
  for(let i=0;i<3;i++){const y=1430+i*65;await icon(path.join(owner,compare[i][0]),90,y+13,38,38);await txt(compare[i][1],147,y+8,480,48,30);await txt(compare[i][2],645,y+8,119,48,32,true,'right');}
 }else{
  await txt('Особенности босса',75,220,707,54,43,true);
  await icon(path.join(root,'MAterials/UI Screens/Main Screen Elements/Extracted/Effect_Shield.png'),100,307,104,112);
  await txt('Сейчас: Укрепление',228,304,530,54,38,true);
  await txt('Блок ×5',239,365,500,43,34);
  await txt('Прямые попадания героя: 9 / 16',239,418,520,42,28);
  await progress(243,473,509,44,9/16,'#06C9F5');
  await txt('Цикл защиты',75,568,707,54,43,true);
  const phase=[[637,120,'Обычная фаза · 6 с','Базовый блок.'],[776,160,'Укрепление','Блок ×5. Пробивается 16 успешными\nпрямыми попаданиями героя.'],[951,123,'Уязвимость · 6 с','Блок ×0,25. Затем цикл повторяется.']];
  for(let i=0;i<3;i++){
   const [y,h,title,body]=phase[i];await txt(String(i+1),101,y+32,60,50,40,true,'center','#FFFFFF');
   await txt(title,214,y+13,543,48,34,true);await txt(body,214,y+63,543,h-72,29);
  }
  await icon(info,99,1125,60,60);await txt('Что поможет',184,1109,575,43,34,true);await txt('Точность и частые атаки ускоряют\nпробитие защиты.',184,1161,575,75,30);
  await txt('Сопротивления',75,1274,707,52,43,true);
  await icon(path.join(ui,'EffectIcons/effect_stun.png'),99,1350,53,53);await txt('Оглушение: длительность ×0,2',174,1350,586,58,30);
  await txt('Активные эффекты',75,1443,707,52,43,true);
  await icon(path.join(ui,'EffectIcons/effect_stun.png'),93,1520,85,85);await txt('Оглушение',196,1536,260,50,34,true);await icon(info,460,1541,40,40);await txt('Осталось 0,3 с',538,1541,220,43,28);
 }
 const flat=await sharp(path.join(clean,`Boss_${screen}_Clean.png`)).composite(layers).png().toBuffer();
 const bg=await sharp(path.join(ui,'HeroScreen/GreenFields.png')).resize(852,1846,{fit:'cover'}).modulate({brightness:0.3,saturation:0.7}).png().toBuffer();
 const full=await sharp(bg).composite([{input:flat,left:0,top:0}]).png().toBuffer();
 fs.writeFileSync(path.join(out,`Boss_${screen}_Paper.png`),full);
 await sharp(full).resize(390,845).png().toFile(path.join(out,`Boss_${screen}_Phone_390.png`));
 audit.push({screen,canvas:[852,1846],textBoxes:boxes,allTextFits:true,assets:'Clean base rebuilt from actual Sprites via build-assets.cjs; existing project icons and fonts layered on top.'});return full;
}
(async()=>{
 cp.execFileSync(process.execPath,[path.join(base,'build-assets.cjs')],{stdio:'pipe'});
 const a=await build(false),b=await build(true);
 await sharp({create:{width:1744,height:1846,channels:4,background:'#293246'}}).composite([{input:a,left:0,top:0},{input:b,left:892,top:0}]).png().toFile(path.join(out,'Paper_Comparison.png'));
 fs.writeFileSync(path.join(out,'layout-audit.json'),JSON.stringify({mode:'Offline paper composite, not a Unity screenshot.',fontFiles:['NunitoSans-800.ttf'],checks:audit},null,2));
 console.log(JSON.stringify({output:out,textFits:true,screens:audit.length}));
})().catch(e=>{console.error(e);process.exitCode=1;});
