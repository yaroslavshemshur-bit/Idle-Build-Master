const fs=require('fs'),path=require('path'),crypto=require('crypto');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const target=path.resolve(__dirname,'../../../../Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Resources/InfoPopup');
const defs=JSON.parse(fs.readFileSync(path.join(__dirname,'sprites.json'))).sprites;
(async()=>{
 fs.mkdirSync(target,{recursive:true});
 const evidence={};
 for(const name of ['BlueHeader.png','panel_cream.png']){
  const {data,info}=await sharp(path.join(__dirname,name)).ensureAlpha().raw().toBuffer({resolveWithObject:true});
  const scan=y=>{let lo=info.width,hi=-1;for(let x=0;x<info.width;x++)if(data[(y*info.width+x)*4+3]>=128){lo=Math.min(lo,x);hi=x;}return [lo,hi];};
  evidence[name]={width:info.width,height:info.height,alphaRows:[0,1,10,20,30,100,107,info.height-1].filter(y=>y<info.height).map(y=>({y,span:scan(y)}))};
 }
 evidence.placement='Equal width 711 source pixels. Header top=0, body top=107; full header height=127, overlap=20. Body drawn above header. Runtime scales these by popup width/711.';
 fs.writeFileSync(path.join(__dirname,'header-alignment.json'),JSON.stringify(evidence,null,2));
 await sharp({create:{width:711,height:795,channels:4,background:'#394659'}}).composite([
  {input:path.join(__dirname,'BlueHeader.png'),left:0,top:0},
  {input:path.join(__dirname,'panel_cream.png'),left:0,top:107}
 ]).png().toFile(path.join(__dirname,'header-alignment-preview.png'));
 for(const d of defs){
  const file=path.join(target,d.name+'.png');fs.copyFileSync(path.join(__dirname,d.name==='header_blue'?'BlueHeader.png':d.name+'.png'),file);
  const [l,b,r,t]=d.name==='header_blue'?[32,20,32,32]:d.borderLeftBottomRightTop;
  if(!fs.existsSync(file+'.meta'))fs.writeFileSync(file+'.meta',`fileFormatVersion: 2\nguid: ${crypto.randomBytes(16).toString('hex')}\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  isReadable: 0\n  textureType: 8\n  spriteMode: 1\n  spritePixelsToUnits: 100\n  spriteMeshType: 0\n  spriteAlignment: 0\n  spritePivot: {x: 0.5, y: 0.5}\n  spriteBorder: {x: ${l}, y: ${b}, z: ${r}, w: ${t}}\n  alphaIsTransparency: 1\n  maxTextureSize: 2048\n  textureSettings:\n    filterMode: 1\n    wrapU: 1\n    wrapV: 1\n  textureCompression: 0\n`);
 }
 console.log(JSON.stringify(evidence));
})();
