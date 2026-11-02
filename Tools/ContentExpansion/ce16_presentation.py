"""Publish CE15 stable art bindings into existing presentation assets, never gameplay data.
Run --write only when all CE15 assets are ready; default checks byte reproducibility.
"""
from pathlib import Path
import argparse, json, re, hashlib

ROOT=Path(__file__).resolve().parents[2]
P=ROOT/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/Presentation'

def blocks(text, section, field='id'):
    m=re.search(r'^  '+section+r':(?: \[\])?\n',text,re.M)
    if not m: raise ValueError(section)
    end=re.search(r'^  [A-Za-z_][^\n]*:',text[m.end():],re.M)
    stop=m.end()+end.start() if end else len(text)
    body=text[m.end():stop]
    rows={}
    for row in re.split(r'(?m)(?=  - '+field+r': )',body):
        if row.strip(): rows[row.splitlines()[0].split(': ',1)[1]]=row
    return m.start(),stop,rows

def merge(text, section, additions, field='id'):
    start,stop,rows=blocks(text,section,field)
    rows.update(additions)
    return text[:start]+'  '+section+':\n'+''.join(rows.values())+text[stop:]

def ref(row): return re.search(r'(?:sprite|icon): (\{[^}]+\})',row).group(1)
def sprite(a): return '{fileID: 21300000, guid: '+a['guid']+', type: 3}'
def hero_row(id, art, text=None): return f'  - id: {id}\n    text: {text or id}\n    sprite: {art}\n'
def rect(values):
    return '    visiblePixels:\n      serializedVersion: 2\n'+''.join(f'      {k}: {v}\n' for k,v in zip(('x','y','width','height'),values))
def world_row(id,art,bounds=(0,0,0,0)):return f'  - id: {id}\n    sprite: {art}\n'+rect(bounds)
def bounds(a):
    checks=json.loads((ROOT/'Docs/ContentExpansion/Staging/CE15/ArtChecks.json').read_text(encoding='utf-8'))
    entry=next(r for r in checks['results'] if r['id']==a['id'])
    assert entry['pass'] and entry['size']==a['size'],a['id']
    assert hashlib.sha256((ROOT/a['path']).read_bytes()).hexdigest()==a['sha256'],a['id']
    x0,y0,x1,y1=entry['visibleBounds']
    return x0,a['size'][1]-y1,x1-x0,y1-y0

def publish(write=False):
    manifest=json.loads((ROOT/'Docs/ContentExpansion/Staging/CE15/ArtManifest.json').read_text(encoding='utf-8'))
    art={a['id']:a for a in manifest['assets']}
    missing=[a['id'] for a in art.values() if not a['ready'] or not (ROOT/a['path']).is_file()]
    if missing:raise ValueError('CE15 delivery incomplete: '+', '.join(missing))
    changed={}
    for name in ('PowerChoicePresentation.asset','PowersBrowserPresentation.asset'):
        text=(P/name).read_text(encoding='utf-8')
        add={id:f'  - powerId: {id}\n    icon: {sprite(art[id])}\n    style: 1\n    displayedLevel: 1\n' for id in art if id.startswith('P')}
        changed[name]=merge(text,'entries',add,'powerId')
    hero=(P/'HeroScreenCatalog.asset').read_text(encoding='utf-8');world=(P/'WorldScreenCatalog.asset').read_text(encoding='utf-8')
    hr=blocks(hero,'entries')[2];wr=blocks(world,'art')[2]
    role_keys={'B':'goblin','F':'archer','A':'guard','S':'goblin','E':'location-01.slot-071.hobgoblin-1'}
    portrait_roles={'B':'grunt','F':'scout','A':'guard','S':'grunt','E':'hobgoblin'}
    portraits={role:next(v for k,v in wr.items() if k.startswith('portrait.location-01.') and '.'+name+'-' in k) for role,name in portrait_roles.items()}
    hnew={};wnew={};backs={};actor_bounds=[];count=0
    for n in (2,3,4):
        fixture=json.loads((ROOT/f'Docs/ContentExpansion/Fixtures/CE03/location-0{n}.json').read_text(encoding='utf-8'))
        labels={r['code']:r['en'] for r in fixture['labels']['roles']}
        for enemy in fixture['enemies']:
            id=enemy['id'];role=enemy['role']
            if role=='Boss':
                a=art[f'Boss{n}'];r=sprite(a);label=fixture['labels']['boss']['en'];x,y,w,h=bounds(a)
                # Keep a distinct portrait key; display crop uses upper body without changing combat source.
                portrait=art[f'BossPortrait{n}'];wnew['portrait.'+id]=world_row('portrait.'+id,sprite(portrait),bounds(portrait))
                iw,ih=a['size']
                actor_bounds.append(f'  - sprite: {r}\n    local:\n      serializedVersion: 2\n      x: {(x-iw*.5)/100}\n      y: {(y-ih*.5)/100}\n      width: {w/100}\n      height: {h/100}\n')
            else:
                r=ref(hr[role_keys[role]]);label=labels[role];count+=1
                portrait=portraits[role]
                wnew['portrait.'+id]=re.sub(r'^  - id: [^\n]+','  - id: portrait.'+id,portrait)
            hnew[id]=hero_row(id,r,label);wnew[id]=world_row(id,r)
        loc=f'location-0{n}';a=art[f'Location0{n}'];r=sprite(a)
        backs[loc]=f'  - locationId: {loc}\n    sprite: {r}\n'
        wnew[loc]=world_row(loc,r)
        wnew['location.thumbnail.'+loc]=world_row('location.thumbnail.'+loc,sprite(art[f'Location0{n}Thumbnail']))
        wnew['location.stage.'+loc]=world_row('location.stage.'+loc,sprite(art[f'Location0{n}StageThumbnail']))
    for status,id in manifest['statusAliases'].items():hnew[status]=hero_row(status,sprite(art[id]))
    for id in art:
        if id.startswith('P'):hnew[id]=hero_row(id,sprite(art[id]))
    hero=merge(hero,'entries',hnew);hero=merge(hero,'locationBackdrops',backs,'locationId')
    # Preserve prior actor bounds and idempotently replace only the three CE15 sprite records.
    start=hero.index('  actorBounds:');end=hero.index('  font:',start)
    old=hero[start:end]
    rows=re.split(r'(?m)(?=  - sprite: )',old)[1:]
    bossguids={art[f'Boss{n}']['guid'] for n in (2,3,4)}
    rows=[r for r in rows if not any(g in r.splitlines()[0] for g in bossguids)]
    hero=hero[:start]+'  actorBounds:\n'+''.join(rows+actor_bounds)+hero[end:]
    palettes='  actorPalettes:\n'+''.join(f'  - locationId: location-0{n}\n    tint: {c}\n' for n,c in [(2,'{r: 0.88, g: 0.94, b: 1, a: 1}'),(3,'{r: 1, g: 0.88, b: 0.78, a: 1}'),(4,'{r: 0.86, g: 0.88, b: 1, a: 1}')])
    hero=re.sub(r'^  actorPalettes:\n(?:  -[^\n]*\n|    [^\n]*\n)*','',hero,flags=re.M)
    hero+=palettes
    changed['HeroScreenCatalog.asset']=hero
    equip=(P/'EquipmentScreenCatalog.asset').read_text(encoding='utf-8');items={};effects={}
    collections=(P/'CollectionsCatalog.asset').read_text(encoding='utf-8');cn={}
    for index,(key,id) in enumerate(manifest['itemRuntimeIds'].items(),6):
        a=art[key];r=sprite(a);items[id]=world_row(id,r).split('    visiblePixels:')[0]
        for effect in {'I002':['I002.dex'],'I003':['I003.acc','I003.ev'],'I004':['I004.hp','I004.regen']}[key]:
            effects[effect]=world_row(effect,r).split('    visiblePixels:')[0]
        wnew[id]=world_row(id,r);cn[f'C00{index}']=f'  - id: C00{index}\n    icon: {r}\n'+rect(bounds(a))
    changed['EquipmentScreenCatalog.asset']=merge(merge(equip,'itemIcons',items),'effectIcons',effects)
    changed['CollectionsCatalog.asset']=merge(collections,'entries',cn)
    changed['WorldScreenCatalog.asset']=merge(world,'art',wnew)
    art_bounds_name='../../../Resources/CombatParticipant/ArtBounds.asset'
    participant=(P/art_bounds_name).read_text(encoding='utf-8');portrait_bounds={}
    for n in (2,3,4):
        a=art[f'BossPortrait{n}'];x,y,w,h=bounds(a);iw,ih=a['size'];r=sprite(a)
        portrait_bounds[r]=f'  - sprite: {r}\n    bounds:\n      serializedVersion: 2\n      x: {x/iw}\n      y: {y/ih}\n      width: {w/iw}\n      height: {h/ih}\n'
    changed[art_bounds_name]=merge(participant,'entries',portrait_bounds,'sprite')
    assert count==910,count
    for name,data in changed.items():
        path=P/name
        if write:path.write_text(data,encoding='utf-8')
        else:assert path.read_text(encoding='utf-8')==data,'Outdated '+name
    result={'ordinaryActors':count,'bosses':3,'powers':25,'namedItems':4,'timedStatusAliases':5,'catalogs':{name:hashlib.sha256(data.encode()).hexdigest() for name,data in changed.items()}}
    if write:
        out=ROOT/'Docs/ContentExpansion/Evidence/CE16';out.mkdir(parents=True,exist_ok=True)
        (out/'PresentationHashes.json').write_text(json.dumps(result,indent=2)+'\n',encoding='utf-8')
    print(json.dumps(result,indent=2))
if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--write',action='store_true');args=parser.parse_args();publish(args.write)
