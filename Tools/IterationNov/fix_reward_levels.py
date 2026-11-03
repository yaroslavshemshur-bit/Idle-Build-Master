"""Correct item levels on cloned Location 05–08 reward profiles."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[2]
path = root / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/GameContent.asset'
content = path.read_text(encoding='utf-8')
section_start = content.index('\n  rewardProfiles:\n')
section_end = content.index('\n  powerExpModifiers:\n', section_start)
section = content[section_start:section_end]
blocks = re.split(r'(?=^  - encounterId: )', section, flags=re.M)
by_id = {match[1]: block for block in blocks if (match := re.match(r'  - encounterId: ([^\n]+)', block))}
fixed = 0
for index, block in enumerate(blocks):
    match = re.match(r'  - encounterId: location-0([5-8])\.(?:encounter-(\d{3})|boss-encounter)\n', block)
    if not match:
        continue
    location = int(match[1])
    source_id = re.match(r'  - encounterId: ([^\n]+)', block)[1].replace(f'location-{location:02d}', 'location-04', 1)
    source_levels = [int(value) for value in re.findall(r'(?m)^      itemLevel: (\d+)$', by_id[source_id])]
    levels = re.findall(r'(?m)^      itemLevel: (\d+)$', block)
    assert levels, (location, match[2])
    expected = [level + 70 * (location - 4) for level in source_levels]
    assert len(levels) == len(expected) and ([int(level) for level in levels] in (source_levels, expected)), (location, match[2], levels, expected)
    if [int(level) for level in levels] != expected:
        cursor = iter(expected)
        blocks[index] = re.sub(r'(?m)^(      itemLevel: )\d+$', lambda m: m[1] + str(next(cursor)), block)
        fixed += 1
if fixed:
    path.write_text(content[:section_start] + ''.join(blocks) + content[section_end:], encoding='utf-8')
print(f'Corrected {fixed} reward profiles')
