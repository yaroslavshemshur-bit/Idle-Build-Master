"""Import the four approved future backgrounds and bind them to Locations 05–08."""
from pathlib import Path
import re, shutil, uuid

root=Path(__file__).resolve().parents[2]
project=root/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project'
source=root/'MAterials/UI Screens/Backgrounds'
art=project/'Art/UI/ContentExpansion'
presentation=project/'Content/Authoring/Presentation'
names={
    5:'Cheerful Autumn Forest Battlefield.png',
    6:'Snowy Evergreen Battle Landscape.png',
    7:'Cartoon Desert Canyon Game Background.png',
    8:'Peaceful Ruined Arch Countryside.png',
}
template=(art/'location04_background.png.meta').read_text(encoding='utf-8')
hero=presentation/'HeroScreenCatalog.asset'
world=presentation/'WorldScreenCatalog.asset'
hero_text=hero.read_text(encoding='utf-8')
world_text=world.read_text(encoding='utf-8')
hero_rows=''
world_rows=''
for location,filename in names.items():
    path=art/f'location{location:02d}_background.png'
    src=source/filename
    if not path.exists():shutil.copyfile(src,path)
    else:assert path.read_bytes()==src.read_bytes(),path
    guid=uuid.uuid5(uuid.NAMESPACE_URL,f'IBM/November/location-{location:02d}/backdrop').hex
    sprite_id=uuid.uuid5(uuid.NAMESPACE_URL,f'IBM/November/location-{location:02d}/backdrop/sprite').hex
    meta=re.sub(r'(?m)^guid: [0-9a-f]+$',f'guid: {guid}',template)
    meta=re.sub(r'(?m)^    spriteID: [0-9a-f]+$',f'    spriteID: {sprite_id}',meta)
    meta_path=Path(str(path)+'.meta')
    if meta_path.exists():assert meta_path.read_text(encoding='utf-8')==meta,meta_path
    else:meta_path.write_text(meta,encoding='utf-8')
    location_id=f'location-{location:02d}'
    if f'  - locationId: {location_id}\n' not in hero_text:
        hero_rows+=f'  - locationId: {location_id}\n    sprite: {{fileID: 21300000, guid: {guid}, type: 3}}\n'
    for kind in (location_id,'location.thumbnail.'+location_id,'location.stage.'+location_id):
        if f'  - id: {kind}\n' in world_text:continue
        world_rows+=f'  - id: {kind}\n    sprite: {{fileID: 21300000, guid: {guid}, type: 3}}\n    visiblePixels:\n      serializedVersion: 2\n      x: 0\n      y: 0\n      width: 0\n      height: 0\n'
if hero_rows:
    marker='  bodyFont:'
    assert marker in hero_text
    hero.write_text(hero_text.replace(marker,hero_rows+marker,1),encoding='utf-8')
if world_rows:
    marker='  completed:'
    assert marker in world_text
    world.write_text(world_text.replace(marker,world_rows+marker,1),encoding='utf-8')
