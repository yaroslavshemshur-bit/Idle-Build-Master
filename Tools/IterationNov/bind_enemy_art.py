"""Bind every authored Location 05–08 enemy to Hero and World art IDs."""
from pathlib import Path
import json
import re

root = Path(__file__).resolve().parents[2]
project = root / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project'
content = (project / 'Content/Authoring/GameContent.asset').read_text(encoding='utf-8')
world_path = project / 'Content/Authoring/Presentation/WorldScreenCatalog.asset'
world = world_path.read_text(encoding='utf-8')
hero_path = project / 'Content/Authoring/Presentation/HeroScreenCatalog.asset'
hero = hero_path.read_text(encoding='utf-8')
# Earlier generated rows can sit after actorBounds; keep all enemy labels inside entries.
bounds_start = hero.index('  actorBounds:')
backdrops_start = hero.index('  locationBackdrops:', bounds_start)
misplaced = re.search(r'(?m)^  - id: location-0[5-8]\.', hero[bounds_start:backdrops_start])
if misplaced:
    move_start = bounds_start + misplaced.start()
    moved = hero[move_start:backdrops_start]
    hero = hero[:move_start] + hero[backdrops_start:]
    hero = hero.replace('  actorBounds:', moved + '  actorBounds:', 1)
    hero_path.write_text(hero, encoding='utf-8')
localized = {row['key']: row['text'] for row in json.loads((project / 'Resources/Localization/en.json').read_text(encoding='utf-8'))['entries']}

enemies_section = content.split('\n  enemies:\n', 1)[1].split('\n  effects:\n', 1)[0]
enemy_ids = sorted(set(re.findall(r'^  - id: (location-0[5-8]\.slot-\d{3}\.[a-z-]+-\d+)$', enemies_section, re.M)))
bosses = {
    5: 'location-05.amber-keeper',
    6: 'location-06.frost-guardian',
    7: 'location-07.sunstone-titan',
    8: 'location-08.ruin-sentinel',
}
assert len(enemy_ids) > 1080, len(enemy_ids)
assert all(f'  - id: {boss}\n' in content for boss in bosses.values())
ids = enemy_ids + list(bosses.values())

def art_guid(location, role, portrait):
    family = 'EnemyPortraits' if portrait else 'EnemySprites'
    name = ('portrait' if portrait else 'enemy') + f'_l{location:02d}_{role}.png.meta'
    meta = (project / 'Art/UI' / family / name).read_text(encoding='utf-8')
    return re.search(r'(?m)^guid: ([0-9a-f]{32})$', meta).group(1)

world_rows = []
hero_rows = []
for enemy_id in ids:
    location = int(enemy_id[9:11])
    role = 'boss' if enemy_id in bosses.values() else enemy_id.rsplit('.', 1)[1].rsplit('-', 1)[0].replace('-', '_')
    assert enemy_id in localized, enemy_id
    sprite_guid = art_guid(location, role, False)
    if f'  - id: {enemy_id}\n' not in hero:
        hero_rows.append(f'  - id: {enemy_id}\n    text: {json.dumps(localized[enemy_id], ensure_ascii=False)}\n    sprite: {{fileID: 21300000, guid: {sprite_guid}, type: 3}}\n')
    for portrait in (True, False):
        key = ('portrait.' if portrait else '') + enemy_id
        if f'  - id: {key}\n' in world:
            continue
        guid = art_guid(location, role, portrait)
        world_rows.append(
            f'  - id: {key}\n'
            f'    sprite: {{fileID: 21300000, guid: {guid}, type: 3}}\n'
            '    visiblePixels:\n'
            '      serializedVersion: 2\n'
            '      x: 0\n'
            '      y: 0\n'
            '      width: 0\n'
            '      height: 0\n'
        )

if world_rows:
    marker = '  completed:'
    assert marker in world
    world_path.write_text(world.replace(marker, ''.join(world_rows) + marker, 1), encoding='utf-8')
if hero_rows:
    marker = '  actorBounds:'
    assert marker in hero
    hero_path.write_text(hero.replace(marker, ''.join(hero_rows) + marker, 1), encoding='utf-8')
print(f'Authored {len(ids)} enemies; added {len(hero_rows)} Hero and {len(world_rows)} World entries')
