import json,re
from pathlib import Path
root=Path(__file__).resolve().parents[2];e=root/'Docs/ThreeEnemyFormation/BalanceAcceptance'
a=json.loads((root/'Docs/ThreeEnemyFormation/before-catalog.json').read_text())
enemies={x['id']:x for x in a['enemies']}
number=lambda n:float(n['coefficient'])*10**int(n['exponent'])
text=(e/'sources/current.asset.txt').read_text(encoding='utf-8-sig');rows=[]
for slot in range(61,71):
 encounter=f'location-01.encounter-{slot:03}';front=f'location-01.slot-{slot:03}.runt-1'
 hp=number(enemies[front]['maxHp']);target=1.5*hp
 candidates=[x for x in a['enemies'] if x['id'].startswith('location-01.') and x['id'].endswith('.runt-2')]
 rear=min(candidates,key=lambda x:(abs(number(x['maxHp'])-target),x['id']))
 ids=[front,rear['id'],rear['id'][:-1]+'3']
 pattern=r'(  - id: '+re.escape(encounter)+r'\n    enemyIds:\n)(?:    - [^\n]+\n)+'
 text,n=re.subn(pattern,lambda m:m[1]+''.join('    - '+id+'\n' for id in ids),text)
 assert n==1
 rows.append(dict(encounter=encounter,ids=ids,hpBefore=4*hp,hpCandidate=sum(number(enemies[id]['maxHp']) for id in ids),firstTargetHpUnchanged=True,oldDamage=sum(number(enemies[f'location-01.slot-{slot:03}.runt-{i}']['minDamage'])/enemies[f'location-01.slot-{slot:03}.runt-{i}']['attackIntervalSeconds'] for i in range(1,5)),candidateDamage=sum(number(enemies[id]['minDamage'])/enemies[id]['attackIntervalSeconds'] for id in ids)))
(e/'sources/candidate.asset.txt').write_text(text,encoding='utf-8')
(e/'Candidate10.json').write_text(json.dumps(rows,indent=2),encoding='utf-8')
print('Candidate prepared: only ten encounter rosters changed; no definitions or rewards changed')
