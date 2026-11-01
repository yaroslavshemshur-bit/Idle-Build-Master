"""Read-only CE01 evidence; run from repository root."""
from pathlib import Path
import json,re
p=Path('Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project')
locales={l:{e['key'] for e in json.loads((p/f'Resources/Localization/{l}.json').read_text(encoding='utf-8-sig'))['entries']} for l in ['ru','en']}
print('LOCALIZATION | ID | existing RU/EN | absent RU/EN')
ids=[f'P{i:03}' for i in range(11,26)]+['quarry-sigil','scout-charm','warden-heart']+[f'C{i:03}' for i in range(6,9)]+[f'location-{i:02}' for i in range(2,5)]
for id in ids:
 keys=([id,id+'.description','powers.browser.sample.'+id+'.name','powers.browser.sample.'+id+'.description'] if id.startswith('P') else [id,id+'.source',id+'.rule',id+'.effect'] if id.startswith('C') else [id])
 print(id, ' | '.join(l+': present='+','.join(k for k in keys if k in v)+'; absent='+','.join(k for k in keys if k not in v) for l,v in locales.items()))
print('ART | catalog | section | content/key | field | binding')
for f in sorted((p/'Content/Authoring/Presentation').glob('*.asset')):
 section=''; identity=''
 for line in f.read_text(encoding='utf-8-sig').splitlines():
  m=re.match(r'^  (\w+):$',line)
  if m: section=m[1]; identity=''
  m=re.match(r'^  - (powerId|itemId|locationId|id): (.+)$',line)
  if m: identity=m[2]
  m=re.match(r'^    (icon|sprite): (\{.*\})$',line)
  if m and identity: print(f.name,section,identity,m[1],m[2],sep=' | ')
  m=re.match(r'^  (fallbackIcon|backdrop): (\{.*\})$',line)
  if m: print(f.name,'fallback','*',m[1],m[2],sep=' | ')
