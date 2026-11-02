from pathlib import Path
import json,uuid,shutil,hashlib
import subprocess
root=Path.cwd(); art=root/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Art/UI/ContentExpansion'
stage=root/'Docs/ContentExpansion/Staging/CE15'; sources=root/'MAterials/UI Screens/ContentExpansion/CE15/Sources'
art.mkdir(parents=True,exist_ok=True); sources.mkdir(parents=True,exist_ok=True)
ids=[f'P{i:03}' for i in range(11,26)]+['I002','I003','I004','Boss2','Boss3','Boss4','Location02','Location03','Location04']
def guid(key): return uuid.uuid5(uuid.NAMESPACE_URL,'idle-build-master/CE15/'+key).hex
manifest=[]
for id in ids:
 name=('power_'+id if id.startswith('P') else 'item_'+id if id.startswith('I') else 'enemy_'+id.lower() if id.startswith('Boss') else id.lower()+'_background')+'.png'
 manifest.append({'id':id,'path':str((art/name).relative_to(root)).replace('\\','/'),'guid':guid(name),'fileID':21300000,'ready':False})
for row in json.loads((stage/'GenerationSources.json').read_text()):
 id=row['id']; entry=next(x for x in manifest if x['id']==id); target=root/entry['path']
 source=sources/(id+'.png')
 if not source.exists(): shutil.copy2(Path(row['source']),source)
 result=json.loads(subprocess.check_output(['node',str(stage/'resize_art.cjs'),str(source),str(target),id],text=True))
 entry.update(ready=True,**result,sha256=hashlib.sha256(target.read_bytes()).hexdigest())

for entry in manifest:
 p=root/entry['path']; size=2048 if entry['id'].startswith('Location') else 1024 if entry['id'].startswith('Boss') else 512
 meta=f'''fileFormatVersion: 2
guid: {entry['guid']}
TextureImporter:
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  maxTextureSize: {size}
  textureCompression: 0
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  alphaUsage: 1
  alphaIsTransparency: 1
  textureType: 8
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {size}
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 100
    overridden: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: {guid(entry['id']+'-sprite')}
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
'''
 if entry['ready']: Path(str(p)+'.meta').write_text(meta,encoding='utf-8')
entry={'assets':manifest,'statusAliases':{'P013.str':'P013','P016.as':'P016','P016.ev':'P016','P020.debuff':'P020','P021.as':'P021'},'itemRuntimeIds':{'I002':'quarry-sigil','I003':'scout-charm','I004':'warden-heart'}}
(stage/'ArtManifest.json').write_text(json.dumps(entry,indent=2)+'\n')
Path(str(art)+'.meta').write_text(f'fileFormatVersion: 2\nguid: {guid("folder")}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n')
print('Exported',sum(x['ready'] for x in manifest),'of',len(manifest))
