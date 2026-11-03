"""Bind slot-appropriate interim icons until authored item art is available."""
from pathlib import Path

root=Path(__file__).resolve().parents[2]
base=root/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/Presentation'
equipment=base/'EquipmentScreenCatalog.asset'
collections=base/'CollectionsCatalog.asset'
icons={
    'Weapon':'723af7865bd4b5542a415b0212e79d79',
    'Head':'229c71d86c1f2bf4391bf8d690421a97',
    'Chest':'6537641d6c9285b49b77a22b62976c1f',
    'Gloves':'b35fef6eebab99b4993bd22d4a6632b2',
    'Boots':'811dd6e48f85d3c409dbb9b8154f3a1f',
    'Accessory':'1aae79cde60f5494ba062e70ac41cf5a',
}
items=[
    ('goblin-warhorn','Head'),('quarry-mail','Chest'),('raider-blade','Weapon'),
    ('citadel-greaves','Boots'),('amber-bough','Weapon'),('grove-crown','Head'),
    ('frostguard','Chest'),('winterstep','Boots'),('sunstone-edge','Weapon'),
    ('solar-focus','Accessory'),('elder-root','Gloves'),('ruin-helm','Head')]
text=equipment.read_text(encoding='utf-8')
assert '  - id: goblin-warhorn\n' not in text
rows=''.join(f'  - id: {item}\n    sprite: {{fileID: 21300000, guid: {icons[slot]}, type: 3}}\n' for item,slot in items)
text=text.replace('  effectIcons:\n',rows+'  effectIcons:\n',1)
rows=''.join(f'  - id: item.{item}\n    sprite: {{fileID: 21300000, guid: {icons[slot]}, type: 3}}\n' for item,slot in items)
text=text.replace('  minimumCardHeight:',rows+'  minimumCardHeight:',1)
equipment.write_text(text,encoding='utf-8')
text=collections.read_text(encoding='utf-8')
assert '  - id: C013\n' not in text
rows=''.join(f'  - id: C{i+13:03d}\n    icon: {{fileID: 21300000, guid: {icons[slot]}, type: 3}}\n    visiblePixels: {{serializedVersion: 2, x: 0, y: 0, width: 0, height: 0}}\n' for i,(_,slot) in enumerate(items))
text=text.replace('  rowHeight:',rows+'  rowHeight:',1)
collections.write_text(text,encoding='utf-8')
