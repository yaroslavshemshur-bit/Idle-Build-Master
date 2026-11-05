"""One-shot, section-preserving authoring update for the November world expansion."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[2]
ASSET = ROOT / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/GameContent.asset'
raw = ASSET.read_bytes()
assert b'location-05' not in raw
text = raw.decode('utf-8').replace('\r\n', '\n')

def section(name):
    start = text.index('\n  ' + name + ':\n') + 1
    end = text.find('\n  ' + {'locations':'stages','stages':'encounters','encounters':'enemies',
        'enemies':'effects','effects':'powers','powers':'items','items':'lootTables',
        'lootTables':'bossCycles','bossCycles':'rewardProfiles',
        'rewardProfiles':'powerExpModifiers'}[name] + ':\n', start)
    return start, end + 1

def blocks(name):
    a, b = section(name)
    body = text[a:b].split('\n', 1)[1]
    return [piece for piece in re.split(r'(?=^  - )', body, flags=re.MULTILINE) if piece.startswith('  - ')]

def add(name, chunks):
    global text
    _, end = section(name)
    text = text[:end] + ''.join(chunks) + text[end:]

original = {name: blocks(name) for name in ('locations','stages','encounters','enemies','bossCycles','rewardProfiles')}
boss_names = {5:'amber-keeper',6:'frost-guardian',7:'sunstone-titan',8:'ruin-sentinel'}
for name in ('locations','stages','encounters','enemies','bossCycles','rewardProfiles'):
    copies = []
    for number in range(5, 9):
        for block in original[name]:
            if not re.match(r'  - (?:id|encounterId): location-04(?:\.|\n)', block):
                continue
            clone = block.replace('location-04', f'location-{number:02d}').replace('citadel-warden', boss_names[number])
            if name == 'enemies':
                multiplier = 2 ** (number - 4)
                clone = re.sub(r'(coefficient: )(-?\d+)', lambda m: m[1] + str(int(m[2]) * multiplier), clone)
            elif name == 'encounters':
                multiplier = 2 ** (number - 4)
                clone = re.sub(r'(expBudget:\n      coefficient: )(\d+)', lambda m: m[1] + str(int(m[2]) * multiplier), clone)
            elif name == 'rewardProfiles':
                clone = re.sub(r'(      itemLevel: )(\d+)', lambda m: m[1] + str(int(m[2]) + 70 * (number - 4)), clone)
            copies.append(clone)
    add(name, copies)

items = {
    1: [('hobgoblin-bulwark','Accessory',None), ('goblin-warhorn','Head',(10,115))],
    2: [('quarry-sigil','Accessory',None), ('quarry-mail','Chest',(6,120))],
    3: [('scout-charm','Accessory',None), ('raider-blade','Weapon',(5,120))],
    4: [('warden-heart','Chest',None), ('citadel-greaves','Boots',(9,115))],
    5: [('amber-bough','Weapon',(4,50,8)), ('grove-crown','Head',(6,125))],
    6: [('frostguard','Chest',(7,120)), ('winterstep','Boots',(9,120))],
    7: [('sunstone-edge','Weapon',(5,200,0)), ('solar-focus','Accessory',(8,120))],
    8: [('elder-root','Gloves',(11,125)), ('ruin-helm','Head',(6,130))],
}
new_effects, new_items, new_tables = [], [], []
for loc, pair in items.items():
    for side, (item_id, slot, effect) in enumerate(pair, 1):
        if effect:
            stat, factor = effect[:2]
            conversion = len(effect)==3
            exponent = -2 if not conversion else -1 if factor==50 else 0
            coefficient = factor if not conversion else 5 if factor==50 else 2
            kind = 2 if conversion else 1
            source = effect[2] if conversion else 0
            effect_id = 'item.' + item_id
            new_effects.append(f'''  - id: {effect_id}\n    recipient: 1\n    basis: 0\n    trigger: 0\n    operation: 0\n    magnitude:\n      coefficient: {coefficient}\n      exponent: {exponent}\n    probability: 1\n    childEffectIds: []\n    statTarget: {stat}\n    statKind: {kind}\n    sourceStat: {source}\n    durationSeconds: 0\n    cooldownSeconds: 0\n''')
            new_items.append(f'  - id: {item_id}\n    slot: {slot}\n    effectIds:\n    - {effect_id}\n')
        new_tables.append(f'  - id: location-{loc:02d}.named-{side}\n    entries:\n    - itemId: {item_id}\n      weight: 1\n')
for number in range(5,9):
    new_tables.append('  - id: location-%02d.procedural\n' % number +
        '    entries:\n' + ''.join('    - itemId: procedural-'+slot+'\n      weight: 1\n'
        for slot in ('weapon','head','chest','gloves','boots','accessory')))
add('effects', new_effects)
add('items', new_items)
add('lootTables', new_tables)

# Every ordinary encounter gets an independent named roll; the two items occupy
# disjoint 1..5 and 6..10 stage bands. Fixed effects remain on the definition,
# while the generator supplies the usual rarity-dependent ordinary affixes.
profiles = blocks('rewardProfiles')
out = []
seen = set()
weights = '      - 60\n      - 25\n      - 10\n      - 4\n      - 0.9\n      - 0.1\n'
for block in profiles:
    match = re.match(r'  - encounterId: location-(\d\d)\.encounter-(\d\d\d)\n', block)
    if not match:
        out.append(block)
        continue
    loc, slot = map(int, match.groups())
    seen.add((loc, slot))
    block = re.sub(r'    - lootTableId: location-\d\d\.named-elite\n(?:      .*\n)+?(?=    - lootTableId:|\Z)', '', block)
    item_level = re.search(r'      itemLevel: (\d+)', block)
    level = int(item_level[1]) if item_level else 70*(loc-1)+1+(69*(slot-1))//99
    side = 1 if slot <= 50 else 2
    roll = f'    - lootTableId: location-{loc:02d}.named-{side}\n      chance: 0.05\n      rollCount: 1\n      itemLevel: {level}\n      procedural: 1\n      rarityWeights:\n' + weights
    if '    rolls: []\n' in block:
        block = block.replace('    rolls: []\n', '    rolls:\n' + roll)
    else:
        block += roll
    out.append(block)
for loc in range(1, 9):
    for slot in range(1, 101):
        if (loc,slot) in seen:
            continue
        level = 70*(loc-1)+1+(69*(slot-1))//99
        side = 1 if slot <= 50 else 2
        out.append(f'  - encounterId: location-{loc:02d}.encounter-{slot:03d}\n    rolls:\n    - lootTableId: location-{loc:02d}.named-{side}\n      chance: 0.05\n      rollCount: 1\n      itemLevel: {level}\n      procedural: 1\n      rarityWeights:\n' + weights)
# Current owner contract: uniques share the normal rarity draw, everywhere.
for i, block in enumerate(out):
    rolls = re.findall(r'^    - lootTableId:.*?(?=^    - lootTableId:|\Z)', block, re.M | re.S)
    ordinary = [r for r in rolls if '.named-' not in r]
    if not ordinary and rolls:
        ordinary = [re.sub(r'\.named-[^\n]+', '.procedural', rolls[0])]
    for j, roll in enumerate(ordinary):
        match = re.search(r'(      rarityWeights:\n)((?:      - [^\n]+\n){6})(?!      - )', roll)
        if match:
            ordinary[j] = roll[:match.end()] + match[2].splitlines()[-1] + '\n' + roll[match.end():]
    out[i] = block[:block.index('    rolls:')] + '    rolls:\n' + ''.join(ordinary)

a, b = section('rewardProfiles')
text = text[:a] + '  rewardProfiles:\n' + ''.join(out) + text[b:]
ASSET.write_bytes(text.encode('utf-8'))
