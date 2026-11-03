from pathlib import Path
import re
root=Path(__file__).resolve().parents[2]
base=root/'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Content/Authoring/Presentation'
equipment=(base/'EquipmentScreenCatalog.asset').read_text(encoding='utf-8')
world=base/'WorldScreenCatalog.asset'
text=world.read_text(encoding='utf-8')
items=('goblin-warhorn','quarry-mail','raider-blade','citadel-greaves','amber-bough','grove-crown','frostguard','winterstep','sunstone-edge','solar-focus','elder-root','ruin-helm')
rows=''
for item in items:
    assert '  - id: '+item+'\n' not in text
    sprite=re.search(r'  - id: '+item+r'\n    sprite: (\{[^\n]+\})',equipment)[1]
    rows+=f'  - id: {item}\n    sprite: {sprite}\n    visiblePixels:\n      serializedVersion: 2\n      x: 0\n      y: 0\n      width: 0\n      height: 0\n'
text=text.replace('  completed:',rows+'  completed:',1)
world.write_text(text,encoding='utf-8')
