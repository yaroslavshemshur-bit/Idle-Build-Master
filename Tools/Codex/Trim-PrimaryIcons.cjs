// Source preparation: find whole connected artwork, not the old (partly clipped) sprite rect.
const fs=require('fs'),path=require('path'),crypto=require('crypto');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const repo=path.resolve(__dirname,'../..');
const root=path.join(repo,'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/HeroScreen');
const atlas=path.join(root,'CharactersAndIcons.png'),meta=fs.readFileSync(atlas+'.meta','utf8');
const output=path.join(root,'PrimaryIcons');
const guid=id=>crypto.createHash('md5').update('IBM/PrimaryIcons/'+id).digest('hex');
(async()=>{
 fs.mkdirSync(output,{recursive:true});const {data,info}=await sharp(atlas).ensureAlpha().raw().toBuffer({resolveWithObject:true});
 const visited=new Uint8Array(info.width*info.height),queue=new Int32Array(visited.length),components=[];
 for(let seed=0;seed<visited.length;seed++){
  if(visited[seed]||!data[seed*4+3])continue;
  let head=0,tail=1,l=info.width,t=info.height,r=0,b=0;queue[0]=seed;visited[seed]=1;
  while(head<tail){const at=queue[head++],x=at%info.width,y=Math.floor(at/info.width);l=Math.min(l,x);t=Math.min(t,y);r=Math.max(r,x+1);b=Math.max(b,y+1);
   for(let dy=-1;dy<=1;dy++)for(let dx=-1;dx<=1;dx++){const xx=x+dx,yy=y+dy;if(xx<0||yy<0||xx>=info.width||yy>=info.height)continue;const n=yy*info.width+xx;if(!visited[n]&&data[n*4+3]){visited[n]=1;queue[tail++]=n;}}
  }
  components.push({left:l,top:t,width:r-l,height:b-t,count:tail});
 }
 const items=[];
 for(const id of ['str','vit','agi','dex']){
  const section=meta.split('      name: '+id+'\n')[1]||meta.split('      name: '+id+'\r\n')[1];
  const n=k=>Number(section.match(new RegExp('        '+k+': ([0-9.]+)'))[1]);
  const cell={left:Math.ceil(n('x')),top:Math.ceil(info.height-n('y')-n('height')),right:Math.floor(n('x')+n('width')),bottom:Math.floor(info.height-n('y'))};
  const component=components.filter(c=>c.left<cell.right&&c.left+c.width>cell.left&&c.top<cell.bottom&&c.top+c.height>cell.top).sort((a,b)=>b.count-a.count)[0];
  const {left,top,width,height}=component,rect={left,top,width,height},file=path.join(output,id+'.png');
  await sharp(atlas).extract(rect).png().toFile(file);
  if(!fs.existsSync(file+'.meta'))fs.writeFileSync(file+'.meta',`fileFormatVersion: 2\nguid: ${guid(id)}\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureType: 8\n  spriteMode: 1\n  spritePixelsToUnits: 100\n  spriteMeshType: 0\n  alphaIsTransparency: 1\n  maxTextureSize: 512\n  textureCompression: 0\n`);
  items.push({id,rect,connectedArtworkPixels:component.count,guid:guid(id)});
 }
 const evidence=path.join(repo,'Docs/UI/Verification/R20-PrimaryIconSources.json');
 fs.writeFileSync(evidence,JSON.stringify({source:'Assets/Project/Art/UI/HeroScreen/CharactersAndIcons.png',method:'Full alpha > 0 connected component bounds; original pixels, no resampling or padding. Isolated source specks outside artwork are excluded.',items},null,2)+'\n');
 console.log(JSON.stringify(items));
})().catch(e=>{console.error(e);process.exitCode=1;});
