const fs=require('fs'),path=require('path'),crypto=require('crypto');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const dir=__dirname,src=path.join(dir,'Revision04/background.png'),out=path.join(dir,'Revision04/Master');
async function main(){fs.mkdirSync(out,{recursive:true});const dst=path.join(out,'location_01_green_fields_2560.png');
const before=await sharp(src).metadata();if(before.width!==1254||before.height!==1254)throw Error('Unexpected source');
await sharp(src).resize(2560,2560,{kernel:'lanczos3'}).toColourspace('srgb').removeAlpha().withIccProfile('srgb').png().toFile(dst);
const after=await sharp(dst).metadata(),hash=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
const manifest={source:'../background.png',sourceSize:[before.width,before.height],sourceSha256:hash(src),master:path.basename(dst),masterSize:[after.width,after.height],masterSha256:hash(dst),method:'Uniform Lanczos3 upscale, no crop or repaint; NOT native 2560 detail.',colorSpace:after.space,alpha:after.hasAlpha,icc:!!after.icc};
fs.writeFileSync(path.join(out,'Manifest.json'),JSON.stringify(manifest,null,2));console.log(JSON.stringify(manifest));}
main().catch(e=>{console.error(e);process.exitCode=1});
