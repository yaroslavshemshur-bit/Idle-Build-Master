import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';

// Source-PNG alpha against the visible HP/readiness bars while an enemy sweeps
// through every R18 motion sample. Run from the repository root with Node.
const art='Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/';
function png(file){
  const bytes=fs.readFileSync(path.join(art,file));
  if(bytes.subarray(0,8).toString('hex')!=='89504e470d0a1a0a')throw Error('Not PNG: '+file);
  const width=bytes.readUInt32BE(16),height=bytes.readUInt32BE(20);
  if(bytes[24]!==8||bytes[25]!==6)throw Error('Expected RGBA8: '+file);
  let offset=8,parts=[];
  while(offset<bytes.length){
    const length=bytes.readUInt32BE(offset),kind=bytes.toString('ascii',offset+4,offset+8);
    if(kind==='IDAT')parts.push(bytes.subarray(offset+8,offset+8+length));
    offset+=12+length;
    if(kind==='IEND')break;
  }
  const data=zlib.inflateSync(Buffer.concat(parts)),stride=width*4,out=Buffer.alloc(stride*height);
  let pos=0;
  for(let y=0;y<height;y++){
    const filter=data[pos++];
    for(let x=0;x<stride;x++){
      const raw=data[pos++],left=x>=4?out[y*stride+x-4]:0,above=y?out[(y-1)*stride+x]:0;
      const upperLeft=y&&x>=4?out[(y-1)*stride+x-4]:0;
      let prediction=0;
      if(filter===1)prediction=left;
      else if(filter===2)prediction=above;
      else if(filter===3)prediction=Math.floor((left+above)/2);
      else if(filter===4){
        const p=left+above-upperLeft;
        const a=Math.abs(p-left),b=Math.abs(p-above),c=Math.abs(p-upperLeft);
        prediction=a<=b&&a<=c?left:b<=c?above:upperLeft;
      }else if(filter!==0)throw Error('Unsupported PNG filter '+filter);
      out[y*stride+x]=(raw+prediction)&255;
    }
  }
  return {width,height,alpha(x,y){
    x=Math.floor(x);y=Math.floor(y);
    return x>=0&&x<width&&y>=0&&y<height?out[((height-1-y)*width+x)*4+3]:0;
  }};
}
const atlas=png('HeroScreen/CharactersAndIcons.png');
const wide=png('EnemySprites/enemy_hobgoblin_guard.png');
const sprites=[
  {name:'goblin',texture:atlas,rect:{x:365,y:881,w:251,h:253},bounds:{x:-1.255,y:-1.255,w:2.5,h:2.51}},
  {name:'archer',texture:atlas,rect:{x:929,y:881,w:268,h:277},bounds:{x:-1.33,y:-1.375,w:2.66,h:2.75}},
  {name:'enemy_hobgoblin_guard',texture:wide,rect:{x:0,y:0,w:wide.width,h:wide.height},bounds:{x:-4.48,y:-3.77,w:8.96,h:7.54}}
];
function scan(W,H,top,bottom,sprite,hudShift,stepExtra,enemyCount=2,bodySlot=1,barSlot=0){
  const s=W/1206,safeHeight=H-top-bottom;
  const firstLower=.475*safeHeight-10*s;
  const maxHeight=Math.min(.085*safeHeight,(firstLower-.218*safeHeight-16*s-116*s-8*W/360)/2);
  const lower=.475*safeHeight-104*s,step=.125*W+stepExtra*s,middle=lower-step;
  const foot=(slot)=>({x:(slot===0?.63:.81)*W,
    y:bottom+safeHeight-(middle+(slot===1?-step:slot===2?step:0))});
  const bodyFoot=foot(bodySlot),barFoot=foot(barSlot);
  const b=sprite.bounds,ppu=Math.min(W*.2125/b.w,maxHeight*1.25/b.h)*.9;
  const bodyHeight=b.h*ppu;
  const offset=barSlot===0?-hudShift*s:barSlot===1?
    Math.min(0,.86*W-8*s-(.81*W+102.5*s)):0;
  const barLeft=barFoot.x-102.5*s+offset,barTop=barFoot.y+bodyHeight+80*s;
  const bars=[
    {x0:barLeft+28*s,x1:barLeft+205*s,y0:barTop-16*s,y1:barTop},
    {x0:barLeft+28*s,x1:barLeft+205*s,y0:barTop-29*s,y1:barTop-19*s}
  ];
  let maxPixels=0,best=null;
  for(let k=0;k<=40;k++){
    const value=-1+k*.05,scaleX=1+Math.abs(value)*.032,scaleY=1-Math.abs(value)*.032;
    const angle=value*1.8*Math.PI/180,cos=Math.cos(angle),sin=Math.sin(angle);
    let pixels=0,minX=Infinity,maxX=-Infinity,minY=Infinity,maxY=-Infinity;
    for(const bar of bars)
    for(let y=Math.floor(bar.y0);y<bar.y1;y++)
    for(let x=Math.floor(bar.x0);x<bar.x1;x++){
      const px=x+.5,py=y+.5;
      if(px<bar.x0||px>=bar.x1||py<bar.y0||py>=bar.y1)continue;
      const dx=(px-bodyFoot.x+value*6)/ppu,dy=(py-bodyFoot.y)/ppu;
      const lx=b.x+b.w/2+(cos*dx+sin*dy)/scaleX;
      const ly=b.y+(-sin*dx+cos*dy)/scaleY;
      const tx=sprite.rect.x+sprite.rect.w/2+lx*100;
      const ty=sprite.rect.y+sprite.rect.h/2+ly*100;
      if(tx>=sprite.rect.x&&tx<sprite.rect.x+sprite.rect.w&&
         ty>=sprite.rect.y&&ty<sprite.rect.y+sprite.rect.h&&sprite.texture.alpha(tx,ty)>16){
        pixels++;minX=Math.min(minX,px);maxX=Math.max(maxX,px);minY=Math.min(minY,py);maxY=Math.max(maxY,py);
      }
    }
    if(pixels>maxPixels){maxPixels=pixels;best={value,x:[minX,maxX],y:[minY,maxY]};}
  }
  return {sprite:sprite.name,screen:`${W}x${H} inset ${top}/${bottom}`,hudShift,stepExtra,enemyCount,bodySlot,barSlot,maxOpaqueBarPixels:maxPixels,best};
}
const screens=[[1206,2622,180,102],[1080,1920,72,48],[1206,2622,0,0],[1080,1920,144,96]];
const shift=Number(process.argv[2]??0);
const stepExtra=Number(process.argv[3]??0);
let tested=0,hits=0;
for(const screen of screens)for(const sprite of sprites)for(let count=2;count<=3;count++)
for(let body=0;body<count;body++)for(let bar=0;bar<count;bar++){
  const result=scan(...screen,sprite,shift,stepExtra,count,body,bar);
  tested++;
  if(result.maxOpaqueBarPixels>0){hits++;console.log(JSON.stringify(result));}
}
console.log(JSON.stringify({tested,hits,hudShift:shift,stepExtra}));
