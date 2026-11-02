const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
(async()=>{const[src,dst,id]=process.argv.slice(2);let im=sharp(src).ensureAlpha();const {data,info}=await im.raw().toBuffer({resolveWithObject:true});let x0=info.width,y0=info.height,x1=-1,y1=-1;
for(let y=0;y<info.height;y++)for(let x=0;x<info.width;x++)if(data[(y*info.width+x)*4+3]>0){x0=Math.min(x0,x);y0=Math.min(y0,y);x1=Math.max(x1,x);y1=Math.max(y1,y)}
const size=id.startsWith('Location')?1536:id.startsWith('Boss')?1024:512,pad=id.startsWith('Location')?0:16;
if(id.startsWith('Location'))await sharp(src).resize(size,size,{fit:'cover'}).removeAlpha().png().toFile(dst);
else await im.extract({left:x0,top:y0,width:x1-x0+1,height:y1-y0+1}).resize(size-pad*2,size-pad*2,{fit:'contain',background:'#00000000',kernel:'lanczos3'}).extend({top:pad,bottom:pad,left:pad,right:pad,background:'#00000000'}).png().toFile(dst);
console.log(JSON.stringify({sourceAlphaBounds:[x0,y0,x1+1,y1+1],size:[size,size]}));})();
