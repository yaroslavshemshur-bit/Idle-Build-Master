import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import { fileURLToPath } from 'node:url';

const dir=path.dirname(fileURLToPath(import.meta.url));
const page=fs.readFileSync(path.join(dir,'ApprovalPreview.html'),'utf8');
const entry=fs.readFileSync(path.join(dir,'../Task_01_06_07_17_18_Preview.html'),'utf8');
const script=page.match(/<script>([\s\S]*?)<\/script>/)?.[1];
if(!script)throw new Error('Inline preview script missing');
new vm.Script(script,{filename:'ApprovalPreview.html'});
if(!entry.includes('PreviewAssets/ApprovalPreview.html'))throw new Error('Entry link missing');
const art='../../../Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/';
const files=[
  'stats-set-A.svg','stats-set-B.svg',
  art+'HeroScreen/GreenFields.png',art+'HeroScreen/HeroPortrait.png',
  art+'HeroScreen/Owner/Helmet icon.png',art+'HeroScreen/Owner/Armor_icon.png',
  art+'HeroScreen/Owner/Map_Icon_nav.png',art+'HeroScreen/Owner/Arrows_icon.png',
  art+'HeroScreen/Owner/Cards_Icon.png',
  art+'EquipmentIcons/item_procedural_head.png',art+'R21_Shop/icon_bag.png'
];
for(const name of files){
  const filename=path.resolve(dir,name);
  if(!fs.existsSync(filename))throw new Error('Missing image: '+name);
  if(name.endsWith('.png')){
    const data=fs.readFileSync(filename);
    if(data.subarray(0,8).toString('hex')!=='89504e470d0a1a0a')throw new Error('Invalid PNG: '+name);
  }else{
    const svg=fs.readFileSync(filename,'utf8');
    if(!svg.includes('width="256" height="192"')||!svg.includes('</svg>'))throw new Error('Invalid icon sheet: '+name);
  }
}
if(/[🗡👹🪖👑🌲🏜🏔]/u.test(page))throw new Error('Emoji placeholder remains');
console.log('Preview script syntax: OK');
console.log('Entry route: OK');
console.log('Local images: '+files.length+'/'+files.length+' present and readable');
