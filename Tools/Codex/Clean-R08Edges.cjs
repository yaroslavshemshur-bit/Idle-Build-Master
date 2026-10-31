// Apply the R08 extraction update and replace only the three contaminated imports.
// The original restored sheets remain untouched, and .meta files are never written.
const fs=require('node:fs'),path=require('node:path'),cp=require('node:child_process');
const sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
const root=path.resolve(__dirname,'../..');
const source=path.join(root,'MAterials/UI Screens/World/Elements_v1');
const target=path.join(root,'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/World');
const names=['location_row','panel_cream','details_panel_with_header'];
(async()=>{
  const before={};
  for(const n of names)before[n]=await sharp(path.join(target,n+'.png')).ensureAlpha().raw().toBuffer({resolveWithObject:true});
  cp.execFileSync(process.execPath,[path.join(source,'slice-assets.cjs')],{stdio:'pipe'});
  for(const n of names){
    const file=path.join(source,n+'.png');
    const after=await sharp(file).ensureAlpha().raw().toBuffer({resolveWithObject:true});
    const {width:w,height:h}=after.info;
    if(w!==before[n].info.width||h!==before[n].info.height)throw Error('Dimensions changed: '+n);
    let changed=0;
    for(let y=0;y<h;y++)for(let x=0;x<w;x++){
      const i=(y*w+x)*4;
      const old=before[n].data,now=after.data;
      if(now[i+3]!==old[i+3])changed++;
      // All pixels sufficiently far from the rectangular edges/corner arcs remain exact.
      const safe=(x>=32&&x<w-32&&y>=4&&y<h-4)||(y>=32&&y<h-32&&x>=4&&x<w-4);
      if(safe&&![0,1,2,3].every(c=>old[i+c]===now[i+c]))throw Error('Interior changed: '+n+' '+x+','+y);
      if((x<2||y<2||x>=w-2||y>=h-2)&&now[i+3]!==0)throw Error('Dirty perimeter: '+n);
    }
    fs.copyFileSync(file,path.join(target,n+'.png'));
    console.log(n+': '+w+'x'+h+', changed alpha pixels='+changed+', protected interior unchanged, outer perimeter transparent');
  }
})().catch(e=>{console.error(e);process.exit(1)});
