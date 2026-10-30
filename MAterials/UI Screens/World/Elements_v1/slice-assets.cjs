// Deterministic extraction of the owner's supplied cutouts. Run from repository root.
const fs = require('node:fs');
const path = require('node:path');
const sharp = require(process.env.SHARP_MODULE || 'C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const root = __dirname;
const original1 = path.join(root, '../Clean/Separate_pannel1.png');
const original2 = path.join(root, '../Clean/Separate_pannel2.png');
const sources = path.join(root, '_Sources');
const generated = 'C:/Users/Ya/.codex/generated_images/01a12af6-3225-7d03-b23e-3bb74f8db31e';
fs.mkdirSync(sources, {recursive:true});
for (const [file, name] of [
  ['exec-289b53b7-0df4-43fc-aaa9-eb7cc72470b6.png','location_row_restored.png'],
  ['exec-1d781724-e16e-4982-a21d-2dc1722d59a3.png','stage_panels_restored.png']
]) if (!fs.existsSync(path.join(sources,name))) fs.copyFileSync(path.join(generated,file),path.join(sources,name));
const defs = [
  ['button_gold',original1,[604,105,186,78],20,[23,23,23,23]],
  ['button_disabled',original1,[604,492,186,79],21,[24,24,24,24]],
  ['button_gold_wide',original2,[30,589,750,73],22,[25,25,25,25]],
  ['location_thumbnail_socket',original1,[41,38,215,150],19,[22,22,22,22]],
  ['stage_thumbnail_socket',original2,[33,56,220,86],16,[19,19,19,19]],
  ['item_socket',original2,[87,455,94,95],13,[16,16,16,16]],
  ['divider_vertical',original2,[402,427,6,149],3,[0,4,0,4]],
  ['location_row',path.join(sources,'location_row_restored.png'),[15,149,1990,467],78,[34,34,34,34],[780,184]],
  ['stage_row',path.join(sources,'stage_panels_restored.png'),[39,248,1269,162],32,[24,24,24,24],[760,98]],
  ['panel_cream',path.join(sources,'stage_panels_restored.png'),[14,685,1318,475],37,[26,26,26,26],[790,285]],
  ['details_panel_with_header',path.join(sources,'stage_panels_restored.png'),[14,604,1318,556],40,[27,27,27,76],[790,333]],
  ['header_blue',original2,[10,365,790,50],21,[24,0,24,24],null,'top']
];
function mask(w,h,r,kind) {
  const shape=kind==='top'?`<path fill="white" d="M0 ${r}Q0 0 ${r} 0H${w-r}Q${w} 0 ${w} ${r}V${h}H0Z"/>`:
    `<rect width="${w}" height="${h}" rx="${r}" fill="white"/>`;
  return Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}">${shape}</svg>`);
}
(async()=>{
  const sprites = [];
  for (const [name,input,rect,r,border,size,kind] of defs) {
    const [left,top,width,height]=rect;
    // Preserve opaque interior; only the geometric exterior is removed.
    const opaque=await sharp(input).extract({left,top,width,height}).removeAlpha().png().toBuffer();
    const cut=await sharp(opaque).composite([{input:mask(width,height,r,kind),blend:'dest-in'}]).png().toBuffer();
    let png=await sharp(cut).resize(size?.[0]||width,size?.[1]||height,{fit:'fill'}).png().toBuffer();
    // R08: the restored sheets contain foreign pixels outside the illustrated border.
    // Clip only that outer 3px band after resizing, preserving original canvas and RGB.
    const cleanupRadius={location_row:31,panel_cream:22,details_panel_with_header:24}[name];
    if(cleanupRadius){
      const w=size[0],h=size[1],inset=3;
      const alphaMask=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}"><rect x="${inset}" y="${inset}" width="${w-inset*2}" height="${h-inset*2}" rx="${cleanupRadius-inset}" fill="white"/></svg>`);
      png=await sharp(png).composite([{input:alphaMask,blend:'dest-in'}]).png().toBuffer();
    }
    const file=path.join(root,name+'.png'); fs.writeFileSync(file,png);
    const meta=await sharp(png).metadata();
    const {data,info}=await sharp(png).raw().toBuffer({resolveWithObject:true});
    const centerAlpha=data[(Math.floor(info.height/2)*info.width+Math.floor(info.width/2))*4+3];
    if(centerAlpha!==255) throw new Error(name+': interior alpha is not opaque');
    if(r>3&&data[3]!==0) throw new Error(name+': outside corner is not transparent');
    sprites.push({file:name+'.png',width:meta.width,height:meta.height,borderLTRB:[border[0],border[3],border[2],border[1]],
      unityBorderLeftBottomRightTop:border,source:path.relative(root,input).replaceAll('\\','/'),sourceRectXYWH:rect,
      method:input.includes('_Sources')?'AI-restored background, cropped and resized'+(cleanupRadius?'; R08 outer 3px alpha cleanup':''):'Original pixels, cropped with antialiased contour mask',centerAlpha});
  }
  fs.writeFileSync(path.join(root,'sprites.json'),JSON.stringify({pixelsPerUnit:100,textureType:'Sprite (2D and UI)',spriteMode:'Single',alphaIsTransparency:true,filterMode:'Bilinear',mipmaps:false,compression:'None',notes:'Suggested borders; verify in Unity Sprite Editor. Use Image Sliced, not scaling the full image. Import is not performed.',sprites},null,2));
  const tileW=420,tileH=210,cols=3,rows=Math.ceil(sprites.length/cols),layers=[];
  for(let i=0;i<sprites.length;i++){
    const s=sprites[i],x=(i%cols)*tileW,y=Math.floor(i/cols)*tileH;
    const img=await sharp(path.join(root,s.file)).resize(390,160,{fit:'inside',withoutEnlargement:true}).png().toBuffer();
    const m=await sharp(img).metadata();layers.push({input:img,left:x+Math.floor((tileW-m.width)/2),top:y+33+Math.floor((166-m.height)/2)});
    const label=Buffer.from(`<svg width="420" height="30"><text x="14" y="23" font-family="Arial" font-size="16" fill="white">${s.file} (${s.width}×${s.height})</text></svg>`);
    layers.push({input:label,left:x,top:y});
  }
  const w=cols*tileW,h=rows*tileH;
  const bg=Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${w}" height="${h}"><defs><pattern id="p" width="24" height="24" patternUnits="userSpaceOnUse"><rect width="24" height="24" fill="#3a4350"/><path d="M0 0h12v12H0zM12 12h12v12H12z" fill="#46515f"/></pattern></defs><rect width="100%" height="100%" fill="url(#p)"/></svg>`);
  await sharp(bg).composite(layers).png().toFile(path.join(root,'Preview.png'));
  console.log(JSON.stringify(sprites.map(s=>({file:s.file,size:[s.width,s.height],centerAlpha:s.centerAlpha})),null,2));
})().catch(e=>{console.error(e);process.exit(1)});
