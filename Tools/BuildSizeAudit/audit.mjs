// Read-only audit of shipped files and the last Windows/Android asset lists.
// Run from repository root: node Tools/BuildSizeAudit/audit.mjs
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import {inflateSync} from 'node:zlib';
const root = process.cwd();
const project = path.join(root, 'Unity Project [Idle build master]/IdleRPGBuildMaster');
const delivery = 'Builds/Development-Status-Barrier-Nov06';
const out = path.join(root, 'Docs/Technical/BuildSizeAudit20261106');
const log = fs.readFileSync(path.join(root, delivery, 'Editor-builds.log'), 'utf8');
const sections = log.split('Uncompressed usage by category (Percentages based on user generated assets only):').slice(-2);
const bytes = (n,u) => Number(n) * ({kb:1024, mb:1024**2, gb:1024**3}[u]);
const walk = dir => fs.readdirSync(dir, {withFileTypes:true}).flatMap(e => e.isDirectory() ? walk(path.join(dir,e.name)) : [path.join(dir,e.name)]);
function zipEntries(file) {
  const b=fs.readFileSync(file);let end=b.length-22;
  while(end>=Math.max(0,b.length-65557)&&b.readUInt32LE(end)!==0x06054b50)end--;
  if(end<Math.max(0,b.length-65557))throw Error('ZIP directory not found');
  const count=b.readUInt16LE(end+10);let pos=b.readUInt32LE(end+16);const entries=[];
  if(count===65535||pos===0xffffffff)throw Error('ZIP64 is not supported by this audit');
  for(let i=0;i<count;i++){
    if(b.readUInt32LE(pos)!==0x02014b50)throw Error('Invalid ZIP central directory');
    const n=b.readUInt16LE(pos+28),extra=b.readUInt16LE(pos+30),comment=b.readUInt16LE(pos+32);
    entries.push({Path:b.toString('utf8',pos+46,pos+46+n),Bytes:b.readUInt32LE(pos+24),CompressedBytes:b.readUInt32LE(pos+20)});
    pos+=46+n+extra+comment;
  }return entries;
}
const scalar = (s,k) => s.match(new RegExp('^  '+k+': ([^\\r\\n]+)', 'm'))?.[1] ?? null;
function alphaBounds(b,w,h) {
  if(b[24]!==8 || b[25]!==6 || b[28]!==0)return null;
  const chunks=[];
  for(let o=8;o<b.length;){const n=b.readUInt32BE(o);if(b.toString('ascii',o+4,o+8)==='IDAT')chunks.push(b.subarray(o+8,o+8+n));o+=12+n;}
  const raw=inflateSync(Buffer.concat(chunks)), stride=w*4;
  let prev=Buffer.alloc(stride),row=Buffer.alloc(stride),offset=0,minX=w,minY=h,maxX=-1,maxY=-1,transparent=0,nonOpaque=0;
  const paeth=(a,b,c)=>{const p=a+b-c,da=Math.abs(p-a),db=Math.abs(p-b),dc=Math.abs(p-c);return da<=db&&da<=dc?a:db<=dc?b:c;};
  for(let y=0;y<h;y++){
    const f=raw[offset++];if(f>4)throw Error('Invalid PNG filter');
    for(let x=0;x<stride;x++){
      const left=x>=4?row[x-4]:0,up=prev[x],ul=x>=4?prev[x-4]:0;
      row[x]=(raw[offset++]+(f===0?0:f===1?left:f===2?up:f===3?Math.floor((left+up)/2):paeth(left,up,ul)))&255;
    }
    for(let x=0;x<w;x++){const a=row[x*4+3];if(a<255)nonOpaque++;if(a===0)transparent++;else{minX=Math.min(minX,x);minY=Math.min(minY,y);maxX=Math.max(maxX,x);maxY=Math.max(maxY,y);}}
    [prev,row]=[row,prev];
  }
  return {fullyOpaque:nonOpaque===0,transparentFraction:transparent/(w*h),visibleRect:maxX<0?null:{x:minX,y:minY,width:maxX-minX+1,height:maxY-minY+1},outerEmptyFraction:maxX<0?1:1-((maxX-minX+1)*(maxY-minY+1))/(w*h)};
}
const reports = sections.map((s,i) => ({platform:i?'Android':'Windows',
  categories:[...s.split('Used Assets and files')[0].matchAll(/^([A-Za-z ][A-Za-z ]+?)\s+(\d+\.\d+) (kb|mb|gb)\s/gm)].map(m=>({name:m[1].trim(), bytes:bytes(m[2],m[3])})),
  assets:[...s.matchAll(/^\s*(\d+\.\d+) (kb|mb|gb)\s+\d+\.\d+% (.+)$/gm)].map(m=>({path:m[3].trim(),bytes:bytes(m[1],m[2])}))}));
const textures=[];
for (const a of reports[1].assets.filter(a=>a.path.endsWith('.png'))) {
  const p=path.join(project,a.path);
  if(!fs.existsSync(p))continue;
  const b=fs.readFileSync(p), meta=fs.readFileSync(p+'.meta','utf8');
  const w=b.readUInt32BE(16),h=b.readUInt32BE(20);
  const platforms=[...meta.matchAll(/    buildTarget: (.+)\r?\n([\s\S]*?)(?=  - serializedVersion:|  spriteSheet:|$)/g)].map(m=>({target:m[1].trim(),...Object.fromEntries([...m[2].matchAll(/^    (\w+): ([^\r\n]+)/gm)].map(m=>[m[1],m[2].trim()]))}));
  const def=platforms.find(p=>p.target==='DefaultTexturePlatform');
  const effective=platforms.find(p=>p.target==='Android'&&p.overridden==='1')??def;
  const max=Number(effective?.maxTextureSize??scalar(meta,'maxTextureSize')??2048);
  const scale=Math.min(1,max/Math.max(w,h));
  const iw=Math.round(w*scale),ih=Math.round(h*scale);
  const blockSize=(n)=>Math.ceil(iw/n)*Math.ceil(ih/n)*16;
  textures.push({...a,sourceBytes:b.length,width:w,height:h,pngColorType:b[25],estimatedImportWidth:iw,estimatedImportHeight:ih,
    defaultCompression:def?.textureCompression??scalar(meta,'textureCompression'),
    androidCompression:effective?.textureCompression??scalar(meta,'textureCompression'),androidFormat:effective?.textureFormat??'-1',
    alphaAnalysis:alphaBounds(b,w,h),
    mipmaps:meta.match(/enableMipMap: (\d+)/)?.[1],readable:scalar(meta,'isReadable'),
    spriteMode:scalar(meta,'spriteMode'),spriteBorder:scalar(meta,'spriteBorder'),guid:meta.match(/^guid: (.+)$/m)?.[1],platforms,
    estimatedASTC4x4Bytes:blockSize(4),estimatedASTC6x6Bytes:blockSize(6),sha256:crypto.createHash('sha256').update(b).digest('hex')});
}
const groups={};
for(const t of textures){
  let g=t.path.replace(/^Assets\/Project\//,'').split('/');
  const key=g[0]==='Art'?g.slice(0,3).join('/'):g.slice(0,2).join('/');
  const row=groups[key]??={path:key,count:0,bytes:0,astc4x4:0,astc6x6:0,sourceBytes:0};
  row.count++;row.bytes+=t.bytes;row.astc4x4+=t.estimatedASTC4x4Bytes;row.astc6x6+=t.estimatedASTC6x6Bytes;row.sourceBytes+=t.sourceBytes;
}
const hashes={};for(const t of textures)(hashes[t.sha256]??=[]).push(t.path);
const sheets=textures.filter(t=>/\/(CharactersAndIcons|HudSymbols|PaintedPanels|PanelAtlas)\.png$/.test(t.path)).map(t=>({path:t.path,guid:t.guid,references:[]}));
for(const file of walk(path.join(project,'Assets')).filter(f=>/\.(asset|prefab|unity)$/.test(f))){
  const content=fs.readFileSync(file,'utf8');
  for(const sheet of sheets)if(content.includes(sheet.guid)){
    const matches=[...content.matchAll(new RegExp('fileID: (-?[0-9]+), guid: '+sheet.guid,'g'))];
    sheet.references.push({path:path.relative(project,file).replaceAll('\\','/'),fileIDs:[...new Set(matches.map(m=>m[1]))]});
  }
}
const windows=walk(path.join(root,delivery,'Windows')).map(p=>({path:path.relative(root,p).replaceAll('\\','/'),bytes:fs.statSync(p).size})).sort((a,b)=>b.bytes-a.bytes);
const result={source:'e6a25b2',delivery,notes:['Asset sizes are rounded entries from saved Editor log, not APK contribution.','ASTC estimates assume current effective Android max size, no mipmaps; exclude Sprite/serialization overhead; no quality guarantee.','Alpha bounds use original 8-bit noninterlaced RGBA PNGs; visibleRect uses top-left PNG coordinates, not Unity coordinates.','No importer settings, builds or runtime files were changed.'],reports,textureGroups:Object.values(groups).sort((a,b)=>b.bytes-a.bytes),textures,selectedSheetReferences:sheets,exactPngDuplicates:Object.values(hashes).filter(a=>a.length>1),windowsFiles:windows,windowsTotalBytes:windows.reduce((n,a)=>n+a.bytes,0)};
fs.mkdirSync(out,{recursive:true});
fs.writeFileSync(path.join(out,'apk-entries.json'),JSON.stringify(zipEntries(path.join(root,delivery,'IdleBuildMaster-Android-Development.apk')),null,2)+'\n');
fs.writeFileSync(path.join(out,'audit.json'),JSON.stringify(result,null,2)+'\n');
const cols=['path','bytes','sourceBytes','width','height','estimatedImportWidth','estimatedImportHeight','defaultCompression','androidCompression','androidFormat','mipmaps','readable','estimatedASTC4x4Bytes','estimatedASTC6x6Bytes'];
fs.writeFileSync(path.join(out,'textures.csv'),'\uFEFF'+cols.join(',')+'\n'+textures.map(t=>cols.map(c=>JSON.stringify(t[c]??'')).join(',')).join('\n')+'\n');
console.log(JSON.stringify({windowsTotalMiB:result.windowsTotalBytes/1024**2,assets:reports.map(r=>({platform:r.platform,count:r.assets.length,categories:r.categories})),textureCount:textures.length,compression: [...new Set(textures.map(t=>t.defaultCompression))].map(c=>({value:c,count:textures.filter(t=>t.defaultCompression===c).length})),mipmapped:textures.filter(t=>t.mipmaps==='1').length,readable:textures.filter(t=>t.readable==='1').length,groups:result.textureGroups,duplicates:result.exactPngDuplicates},null,2));
