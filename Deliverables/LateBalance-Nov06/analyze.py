"""Read-only production-catalog audit; no gameplay simulation or tuning writes."""
from pathlib import Path
import re, math, json, csv, hashlib

ROOT = Path(__file__).resolve().parents[2]
OUT = Path(__file__).resolve().parent
asset = ROOT / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/GameContent.asset'
text = asset.read_text(encoding='utf-8')

def blocks(name):
    body = re.search(r'^  '+name+r':\n(.*?)(?=^  \w+:|\Z)', text, re.M|re.S)[1]
    return {re.match(r'  - (?:id|encounterId): (.+)', b)[1]: b
            for b in re.split(r'(?=^  - )', body, flags=re.M) if b.startswith('  - ')}

def number(block, key):
    m = re.search(r'    '+key+r':\n      coefficient: (\S+)\n      exponent: (\S+)', block)
    return float(m[1])*10**int(m[2])

locations, enemies, encounters = blocks('locations'), blocks('enemies'), blocks('encounters')
rows = []
for loc in range(1,9):
    prefix = f'location-{loc:02d}'
    d = 70*loc
    choices = re.findall(r'      point: (\d+)\n      kind: 1\n      rewardId:.*?\n      firstRunOnly: (\d)', locations[prefix])
    rows.append(dict(location=loc, depth=d, base_reset_points=math.floor(10**(d/50)),
        progress_exp_factor=math.prod(1+min(i,14)/100 for i in range(1,d//10+1)),
        choices_first_run=len(choices), choices_repeat_run=sum(first=='0' for _, first in choices),
        choice_depths=[70*(loc-1)+math.floor(1+69*int(point)/100) for point,_ in choices],
        first_encounter_base_exp=number(encounters[prefix+'.encounter-001'],'expBudget')))

ratios = {}
for loc in range(5,9):
    prefix=f'location-{loc:02d}'
    checked=0
    for key, block in enemies.items():
        if not key.startswith(prefix+'.slot-'): continue
        base=enemies[key.replace(prefix,'location-04')]
        for stat in ['strength','vitality','agility','dexterity']:
            assert math.isclose(number(block,stat)/number(base,stat),2**(loc-4),rel_tol=1e-10)
        checked+=1
    ratios[loc]={'ordinary_enemy_profiles_checked':checked,'primary_ratio_to_location4':2**(loc-4)}

summary={'source_sha256':hashlib.sha256(asset.read_bytes()).hexdigest(),
         'scope':'Authored values and analytical formulas only; no current gameplay timing measured.',
         'locations':rows,'verified_ratios':ratios}
(OUT/'current.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8')
with (OUT/'reset-curves.csv').open('w',newline='',encoding='utf-8-sig') as f:
    w=csv.writer(f);w.writerow(['depth','current_base_RP','candidate_x3_per_70_after_D280','candidate_x5_per_70_after_D280'])
    for d in range(50,561):
        w.writerow([d,math.floor(10**(d/50)),*[math.floor(10**(d/50) if d<=280 else 10**5.6*r**((d-280)/70)) for r in [3,5]]])
print(json.dumps(summary,ensure_ascii=False,indent=2))
