const fs=require('fs'),path=require('path'),sharp=require('C:/Users/Ya/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');
(async()=>{
 const repo=process.cwd(),base=path.join(repo,'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI');
 const old=path.join(base,'HeroScreen/Owner/Bottom_Back_Simple.png'),tab=path.join(base,'CombatR17Unified/auto_tab.png');
 const panel=await sharp(old).ensureAlpha().raw().toBuffer({resolveWithObject:true});
 const fill=Array.from(panel.data.subarray((400*851+400)*4,(400*851+400)*4+4));
 const t=await sharp(tab).resize(238,67).ensureAlpha().raw().toBuffer({resolveWithObject:true});
 // Match the existing beige; keep the tab's alpha and subtle bevel, darken its outer rim.
 for(let i=0;i<t.data.length;i+=4){let r=t.data[i],g=t.data[i+1],b=t.data[i+2];if(r<115&&g<100&&b<90){t.data[i]=20;t.data[i+1]=21;t.data[i+2]=24;}else{t.data[i]=Math.max(0,Math.min(255,r+fill[0]-232));t.data[i+1]=Math.max(0,Math.min(255,g+fill[1]-214));t.data[i+2]=Math.max(0,Math.min(255,b+fill[2]-190));}}
 const tabPng=await sharp(t.data,{raw:t.info}).png().toBuffer();
 const main=await sharp(old).png().toBuffer();
 let data=await sharp({create:{width:851,height:844,channels:4,background:{r:0,g:0,b:0,alpha:0}}}).composite([{input:main,left:0,top:65},{input:tabPng,left:613,top:0}]).raw().toBuffer();
 // Remove the original top border beneath the joined tab and fill the former rounded corner.
 for(let y=65;y<100;y++)for(let x=613;x<851;x++){
  const k=(y*851+x)*4;
  if(x>=848){data[k]=20;data[k+1]=21;data[k+2]=24;data[k+3]=255;}
  else {data[k]=fill[0];data[k+1]=fill[1];data[k+2]=fill[2];data[k+3]=255;}
 }
 for(let y=25;y<100;y++)for(let x=846;x<851;x++){const k=(y*851+x)*4,j=(200*851+x)*4;for(let c=0;c<4;c++)data[k+c]=panel.data[j+c];}
 const result=await sharp(data,{raw:{width:851,height:844,channels:4}}).png().toBuffer();
 const out=path.join(repo,'MAterials/UI Screens/Combat/R16/R17_JoinedPanel/Bottom_Back_Auto_Joined.png');fs.writeFileSync(out,result);
 fs.writeFileSync(path.join(base,'CombatR17Unified/Bottom_Back_Auto_Joined.png'),result);
 console.log(JSON.stringify({fill,size:[851,844],tab:[613,0,238,67],out}));
})();
