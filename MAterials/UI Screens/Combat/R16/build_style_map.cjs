const fs=require('fs'),path=require('path');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const root=path.resolve(__dirname,'../../../..'),out=path.join(__dirname,'Revision04');
async function main(){
 const src=path.join(root,'MAterials/UI Screens/Chibi RPG Battle Stats Interface.png');
 const e=JSON.parse(fs.readFileSync(path.join(__dirname,'../R15/Compact_Geometry_Evidence.json')));
 const layers=[];
 async function insert(file,x,y,w,h,crop){let im=sharp(file);if(crop)im=im.extract(crop);layers.push({input:await im.resize(w,h,{fit:'contain',background:'#edf0e7'}).png().toBuffer(),left:x,top:y});}
 await insert(src,30,115,330,715);
 for(const [i,id]of ['hero','guard','archer'].entries()){const s=e.sprites[id],a=s.alpha;await insert(path.join(root,e.sourceHashes.atlas.path),410+i*175,115,155,155,{left:a.x,top:a.y,width:a.w,height:a.h});}
 await insert(path.join(out,'background.png'),1025,115,345,345);
 const text=(x,y,t,size=24,color='#203342')=>`<text x="${x}" y="${y}" font-size="${size}" fill="${color}" font-family="Arial">${t}</text>`;
 let svg='<svg xmlns="http://www.w3.org/2000/svg" width="1400" height="930"><rect width="1400" height="930" fill="#edf0e7"/>';
 svg+=text(30,45,'Карта стиля · Green Fields',34)+text(30,82,'Основана на утверждённом референсе и реальных спрайтах. Правила — рабочий разбор.',21);
 svg+=text(30,865,'Утверждённый ориентир',22)+text(410,305,'Исходные игровые спрайты',23)+text(1025,495,'Новый кандидат фона',23);
 const lines=['Крупные формы, простые тени','2–3 основных тона на объект','Крона — масса, а не сотни листьев','Резкий контур — у персонажей','Фон спокойнее по контрасту','1–2 предмета у края рощи','Земля — редкие широкие пятна','Без цветочной россыпи и бликов'];
 lines.forEach((l,i)=>svg+=text(410,355+i*43,l,23));
 svg+=text(410,740,'Цветовые семейства · приблизительно',21);
 ['#68bce1','#4d9c9c','#8fa94b','#e7b878','#85858b','#966c43'].forEach((c,i)=>{svg+=`<rect x="${410+i*92}" y="760" width="80" height="56" rx="8" fill="${c}"/>`;});
 svg+=text(410,865,'Композиция R15 сохранена; стиль не меняет позиции.',20)+text(410,900,'Источники и полные правила: Style_Map.txt',20)+'</svg>';
 await sharp(Buffer.from(svg)).composite(layers).png().toFile(path.join(out,'Style_Map.png'));
}
main().catch(e=>{console.error(e);process.exitCode=1});
