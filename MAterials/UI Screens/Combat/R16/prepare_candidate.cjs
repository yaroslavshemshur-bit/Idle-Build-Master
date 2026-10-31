// Technical resampling only. No generated retouching, repainting or composition changes.
const fs=require('fs'),path=require('path'),crypto=require('crypto');
const sharp=require(process.env.SHARP_MODULE||'C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const dir=__dirname,src=path.join(dir,'Variants/B_Meadow_Edge_source.png'),dst=path.join(dir,'Candidate/GreenFields_B_master_2560.png');
async function main(){fs.mkdirSync(path.dirname(dst),{recursive:true});
 const original=await sharp(src).metadata();if(original.width!==original.height)throw Error('Source must be square; do not distort or silently crop.');
 await sharp(src).resize(2560,2560,{fit:'fill',kernel:'lanczos3'}).toColourspace('srgb').removeAlpha().withIccProfile('srgb').png().toFile(dst);
 const result=await sharp(dst).metadata(),hash=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
 fs.writeFileSync(path.join(dir,'Candidate/Preparation.json'),JSON.stringify({source:'../Variants/B_Meadow_Edge_source.png',sourceWidth:original.width,sourceHeight:original.height,sourceSha256:hash(src),output:path.basename(dst),width:result.width,height:result.height,space:result.space,channels:result.channels,hasAlpha:result.hasAlpha,hasProfile:!!result.icc,outputSha256:hash(dst),method:'Uniform 2560/1254 scaling, Lanczos3; no crop, no compositional edits, no native-detail claim.',directionChosenByOwner:'B — meadow edge',finalVisualApproval:false},null,2));console.log(JSON.stringify({width:result.width,height:result.height,channels:result.channels,space:result.space,hasAlpha:result.hasAlpha,hasICC:!!result.icc}));
}main().catch(e=>{console.error(e);process.exitCode=1;});
