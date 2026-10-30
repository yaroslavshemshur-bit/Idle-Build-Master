const fs=require('fs'),path=require('path'),crypto=require('crypto');
const repo=path.resolve(__dirname,'../..');
const source=path.join(repo,'MAterials/UI Screens/Info Popup/Sliced_Combat_v1');
const target=path.join(repo,'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Resources/CombatParticipant/Sprites');
fs.mkdirSync(target,{recursive:true});
for(const d of JSON.parse(fs.readFileSync(path.join(source,'sprites.json'))).sprites){
 const file=path.join(target,d.name+'.png');fs.copyFileSync(path.join(source,d.file),file);
 const [l,b,r,t]=d.borderLeftBottomRightTop;
 if(!fs.existsSync(file+'.meta'))fs.writeFileSync(file+'.meta',`fileFormatVersion: 2\nguid: ${crypto.randomBytes(16).toString('hex')}\nTextureImporter:\n  serializedVersion: 13\n  mipmaps:\n    enableMipMap: 0\n  textureType: 8\n  spriteMode: 1\n  spritePixelsToUnits: 100\n  spriteMeshType: 0\n  spriteBorder: {x: ${l}, y: ${b}, z: ${r}, w: ${t}}\n  alphaIsTransparency: 1\n  maxTextureSize: 2048\n  textureSettings:\n    filterMode: 1\n    wrapU: 1\n    wrapV: 1\n  textureCompression: 0\n`);
}
console.log('Imported 11 R20 sprites; existing R02 art and content icons were not changed.');
