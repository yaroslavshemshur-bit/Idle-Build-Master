"""Mechanical pixel crops of real frames; no resampling or generated artwork."""
import json
from pathlib import Path
from PIL import Image
root=Path(__file__).resolve().parents[2];out=root/'Docs/ThreeEnemyFormation'
actual=Image.open(out/'WindowsFinal/L3-swarm/battle.png').convert('RGB')
assert actual.size==(436,944)
crop=actual.crop((0,127,436,450));crop.save(out/'Pass-Three-Actual-436.png')
reference=Image.open(root/'Docs/EnemyArt/Wedge-Three-Right.png').convert('RGB')
assert reference.size==crop.size
comparison=Image.new('RGB',(872,323));comparison.paste(reference,(0,0));comparison.paste(crop,(436,0));comparison.save(out/'Pass-Three-Comparison.png')
windows=[];bounds=[]
for path in sorted((out/'WindowsFinal').glob('*/report.json')):
 report=json.loads(path.read_text());assert report['sessionReady'] and not report['recoveryRequired'] and report['errorCount']==0
 windows.append(dict(scenario=path.parent.name,**report))
 layout=path.parent/'layout.json'
 if layout.exists():
  data=json.loads(layout.read_text())
  for body in data['bodies']:
   r=body['visible'];assert r['x']>=-1 and r['x']+r['width']<=data['width']+1
   assert r['y']>=data['height']*.525 and r['y']+r['height']<=data['height']
   bounds.append(dict(scenario=path.parent.name,**body))
assert len(windows)==35
(out/'Verification/Windows.json').write_text(json.dumps(dict(scenarios=windows,visibleBounds=bounds),ensure_ascii=False,indent=2),encoding='utf-8')
(out/'Gallery.html').write_text('''<!doctype html><meta charset="utf-8"><title>Три противника — настоящие кадры</title><style>body{background:#15202b;color:#f4f4f4;font:16px system-ui;margin:30px}img{max-width:100%;height:auto}section{display:flex;gap:16px;flex-wrap:wrap}figure{margin:0 0 24px}figcaption{margin:10px 0}a{color:#8ccdff}</style><h1>Правый клин: эталон слева, плеер справа</h1><p>Одинаковый масштаб: 436 пикселей на поле. Справа — точный crop (0,127)–(436,450) настоящего кадра 436×944; без изменения масштаба.</p><img src="Pass-Three-Comparison.png"><p><a href="CampaignReport.md">Кампания до/после</a> · <a href="Delivery.md">Поставка и ограничения</a></p><h2>Финальные бои и боссы</h2><section>'''+''.join(f'<figure><figcaption>Локация {location} · {kind}</figcaption><img width="436" src="WindowsFinal/L{location}-{kind}/battle.png"></figure>' for location in range(1,5) for kind in ['group','boss'])+'</section>',encoding='utf-8')
print('35 real-player scenarios, native pixel comparison and visible bounds verified')
