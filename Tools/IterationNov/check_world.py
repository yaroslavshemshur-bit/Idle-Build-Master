"""Static checks for the authored eight-location package; no Unity runner needed."""
from pathlib import Path
import re, json, hashlib

root = Path(__file__).resolve().parents[2]
project = root / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project'
text = (project/'Content/Authoring/GameContent.asset').read_text(encoding='utf-8')
names = ['locations','stages','encounters','enemies','effects','powers','items','lootTables','bossCycles','rewardProfiles','powerExpModifiers','affixes']
sections = {}
for i, name in enumerate(names):
    start = text.index('\n  '+name+':\n')+len(name)+5
    end = text.index('\n  '+names[i+1]+':\n',start) if i+1<len(names) else len(text)
    sections[name] = text[start:end]

def entries(name, field='id'):
    chunks = re.split(r'(?=^  - '+field+r': )', sections[name], flags=re.M)
    return {m.group(1):chunk for chunk in chunks if (m:=re.match(r'  - '+field+r': ([^\n]+)',chunk))}

data = {name:entries(name,'encounterId' if name=='rewardProfiles' else 'id') for name in names[:-1]}
for name, records in data.items():
    count = len(re.findall(r'^  - (?:encounterId|id): ',sections[name],re.M))
    assert count==len(records),(name,count,len(records))
assert len(data['locations'])==8
assert len(data['stages'])==88
assert len(data['encounters'])==808
assert len([key for key in data['items'] if not key.startswith('procedural-')])==16
for loc in range(1,9):
    prefix=f'location-{loc:02d}'
    assert len([x for x in data['stages'] if x.startswith(prefix+'.stage-')])==10
    for slot in range(1,101):
        encounter=f'{prefix}.encounter-{slot:03d}'
        assert encounter in data['encounters'] and encounter in data['rewardProfiles'],encounter
        profile=data['rewardProfiles'][encounter]
        expected=prefix+'.named-'+('1' if slot<=50 else '2')
        assert profile.count('lootTableId: '+expected)==1,(encounter,expected)
        assert len(re.findall(r'lootTableId: '+prefix+r'\.named-[12]',profile))==1,encounter
        assert 'rarityWeights:\n      - 60' in profile,encounter
for stage in data['stages'].values():
    assert re.search(r'locationId: (location-\d\d)',stage)[1] in data['locations']
    for ref in re.findall(r'^    - (location-\d\d\.(?:encounter-\d+|boss-encounter))$',stage,re.M):
        assert ref in data['encounters'],ref
for encounter in data['encounters'].values():
    refs=re.findall(r'^    - (location-\d\d\.[^\n]+)$',encounter,re.M)
    assert 1<=len(refs)<=3
    for ref in refs:
        assert ref in data['enemies'],ref
for table in data['lootTables'].values():
    refs=re.findall(r'^    - itemId: ([^\n]+)$',table,re.M)
    assert refs
    for ref in refs: assert ref in data['items'],ref
for profile in data['rewardProfiles'].values():
    for ref in re.findall(r'^    - lootTableId: ([^\n]+)$',profile,re.M):
        assert ref in data['lootTables'],ref
for location in range(5,9):
    for encounter in list(data['encounters']):
        if not encounter.startswith('location-04.'):
            continue
        target=encounter.replace('location-04',f'location-{location:02d}',1)
        base=data['rewardProfiles'][encounter]
        clone=data['rewardProfiles'][target]
        base_levels=[int(n) for n in re.findall(r'^      itemLevel: (\d+)$',base,re.M)]
        clone_levels=[int(n) for n in re.findall(r'^      itemLevel: (\d+)$',clone,re.M)]
        assert clone_levels==[n+70*(location-4) for n in base_levels],target
for item in data['items'].values():
    for ref in re.findall(r'^    - ((?:item\.[^\n]+|I\d+\.[^\n]+))$',item,re.M):
        assert ref in data['effects'],ref
collection_source=(project/'Scripts/Application/Collections.cs').read_text(encoding='utf-8')
unique_collections=re.findall(r'new CollectionDefinition\("C\d+","([^"]+)","([^"]+)"',collection_source)
assert len(unique_collections)==16,len(unique_collections)
assert len({item for item,_ in unique_collections})==16
for item,stage in unique_collections:
    assert item in data['items'] and stage in data['stages'],(item,stage)
    loc=int(stage[9:11]); number=int(stage[-2:])
    expected_band=1 if number<=5 else 2
    table=data['lootTables'][f'location-{loc:02d}.named-{expected_band}']
    assert 'itemId: '+item+'\n' in table,(item,stage)
for locale in ('ru','en'):
    rows=json.loads((project/f'Resources/Localization/{locale}.json').read_text(encoding='utf-8'))['entries']
    keys={row['key'] for row in rows}
    assert len(keys)==len(rows),locale
    for loc in range(1,9): assert f'location-{loc:02d}' in keys
    for item in ('goblin-warhorn','quarry-mail','raider-blade','citadel-greaves','amber-bough','grove-crown','frostguard','winterstep','sunstone-edge','solar-focus','elder-root','ruin-helm'):
        assert item in keys and 'equipment.effect.item.'+item in keys,(locale,item)
hero=(project/'Content/Authoring/Presentation/HeroScreenCatalog.asset').read_text(encoding='utf-8')
backdrops=re.findall(r'^  - locationId: (location-0[1-8])\n    sprite: \{fileID: 21300000, guid: ([0-9a-f]+)',hero,re.M)
assert len(backdrops)==8 and len({location for location,_ in backdrops})==8 and len({guid for _,guid in backdrops})==8
art=project/'Art/UI/ContentExpansion'
images=[art/f'location{location:02d}_background.png' for location in range(2,9)]
assert all(path.is_file() and Path(str(path)+'.meta').is_file() for path in images)
assert len({hashlib.sha256(path.read_bytes()).hexdigest() for path in images})==len(images)
world=(project/'Content/Authoring/Presentation/WorldScreenCatalog.asset').read_text(encoding='utf-8')
world_art=world.split('\n  art:\n',1)[1].split('\n  completed:',1)[0]
art_entries=dict(re.findall(r'^  - id: ([^\n]+)\n    sprite: \{fileID: 21300000, guid: ([0-9a-f]{32}), type: 3\}',world_art,re.M))
world_keys=re.findall(r'^  - id: ([^\n]+)$',world_art,re.M)
assert len(world_keys)==len(set(world_keys))
bosses={5:'location-05.amber-keeper',6:'location-06.frost-guardian',7:'location-07.sunstone-titan',8:'location-08.ruin-sentinel'}
authored_enemies={enemy for enemy in data['enemies'] if enemy.startswith(tuple(f'location-{location:02d}.' for location in range(5,9)))}
assert len(authored_enemies)==1444,len(authored_enemies)
hero_section=hero.split('\n  entries:\n',1)[1].split('\n  actorBounds:',1)[0]
hero_entries=dict(re.findall(r'^  - id: (location-0[5-8]\.[^\n]+)\n    text: [^\n]*\n    sprite: \{fileID: 21300000, guid: ([0-9a-f]{32}), type: 3\}',hero_section,re.M))
hero_keys=re.findall(r'^  - id: ([^\n]+)$',hero_section,re.M)
assert len(hero_keys)==len(set(hero_keys))
for enemy in authored_enemies:
    location=int(enemy[9:11])
    role='boss' if enemy in bosses.values() else enemy.rsplit('.',1)[1].rsplit('-',1)[0].replace('-','_')
    for portrait in (True,False):
        family='EnemyPortraits' if portrait else 'EnemySprites'
        stem=('portrait' if portrait else 'enemy')+f'_l{location:02d}_{role}'
        meta=(project/'Art/UI'/family/(stem+'.png.meta')).read_text(encoding='utf-8')
        guid=re.search(r'(?m)^guid: ([0-9a-f]{32})$',meta).group(1)
        key=('portrait.' if portrait else '')+enemy
        assert art_entries.get(key)==guid,(key,guid)
        if not portrait: assert hero_entries.get(enemy)==guid,(enemy,guid)
print('PASS: 8 locations, 88 stages, 808 encounters/profiles, 16 named-drop bands, RU/EN and 1,444 authored enemy art bindings')
