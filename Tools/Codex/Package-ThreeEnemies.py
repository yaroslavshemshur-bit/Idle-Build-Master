"""Package only the verified standalone player and isolated showcase seeds."""
from pathlib import Path
import hashlib,json,shutil,subprocess,zipfile
root=Path(__file__).resolve().parents[2];build=root/'Builds/ThreeEnemyFormation';docs=root/'Docs/ThreeEnemyFormation'
assert (build/'IdleBuildMaster.exe').is_file()
for name in ['View-ThreeEnemies.cmd','View-ThreeEnemies.ps1']:
 shutil.copyfile(root/'Tools/Codex'/name,build/name)
(build/'Launch-Test.cmd').write_text('@echo off\ncd /d "%~dp0"\nstart "Idle Build Master" "%~dp0IdleBuildMaster.exe" --ibm-save-directory "%~dp0Profile" -logFile "%~dp0Player.log"\n',encoding='ascii')
(build/'README.txt').write_text('Idle Build Master — три противника, Windows Development\n\nРаспакуйте папку целиком.\nLaunch-Test.cmd — новая игра с прогрессом в отдельной папке Profile.\nView-ThreeEnemies.cmd — тройка горностаев на Перевале.\nView-ThreeEnemies.cmd 3 boss — босс Перевала.\nView-ThreeEnemies.cmd 1 group — Зелёные поля. Локации 1/2/3/4.\nsingle / pair / group / boss — 1/2/3 и босс. В локациях 2–4 также swarm / armored / elite / fast / pilot.\nКаждый просмотр использует временную копию демонстрационного профиля. У этих профилей усилена живучесть для осмотра; они не использовались для замеров кампании.\nF8 — существующая тестовая панель ресурсов.\n\nСтарый активный бой с 4–6 врагами может завершиться целиком; следующая новая встреча содержит не более трёх. Переход принимает только проверенные хеши.\nВ Gallery находятся настоящие кадры плеера. В Reports — отчёт и таблицы до/после.\nКампании ограничены часом: полный темп боссов 2–4 и поздней прогрессии не принят. Это локальная тестовая поставка.\n',encoding='utf-8')
gallery=build/'Gallery';gallery.mkdir(exist_ok=True)
for location in range(1,5):
 for kind in ['group','boss','action']:
  for frame in (['hit','fall'] if kind=='action' else ['battle']):
   shutil.copyfile(docs/'WindowsFinal'/f'L{location}-{kind}'/(frame+'.png'),gallery/f'L{location}-{kind}-{frame}.png')
shutil.copyfile(docs/'WindowsFinal/L3-swarm/battle.png',gallery/'Pass-Three.png')
shutil.copyfile(docs/'Pass-Three-Comparison.png',gallery/'Pass-Three-Comparison.png')
(gallery/'index.html').write_text('<!doctype html><meta charset="utf-8"><title>Настоящие бои</title><style>body{font:16px system-ui;background:#15202b;color:white;margin:24px}img{max-width:100%;height:auto}section{display:flex;flex-wrap:wrap;gap:16px}figure{margin:0}</style><h1>Эталон слева, реальный плеер справа</h1><p>Поле 436 px, без изменения масштаба.</p><img src="Pass-Three-Comparison.png"><h2>Бои и боссы</h2><section>'+''.join(f'<figure><p>Локация {location}: {kind}</p><img width="436" src="L{location}-{kind}-battle.png"></figure>' for location in range(1,5) for kind in ['group','boss'])+'</section>',encoding='utf-8')
reports=build/'Reports';reports.mkdir(exist_ok=True)
for name in ['Delivery.md','CampaignReport.md','CampaignComparison.csv','Encounters404.csv','Replacements110.json','All404.json','BaselineRanges.json','BossAndResetStates.json','Protocol.md']:
 shutil.copyfile(docs/name,reports/name)
delivery=(reports/'Delivery.md').read_text(encoding='utf-8').replace('(WindowsFinal)','(../Gallery/index.html)').replace('(Gallery.html)','(../Gallery/index.html)').replace('(Pass-Three-Comparison.png)','(../Gallery/Pass-Three-Comparison.png)').replace('(WindowsShort)','(Verification/WindowSizes.json)').replace('(WindowsNarrow)','(Verification/WindowSizes.json)')
(reports/'Delivery.md').write_text(delivery,encoding='utf-8')
shutil.copytree(docs/'Verification',reports/'Verification',dirs_exist_ok=True)
shutil.copytree(docs/'old-saves',reports/'old-saves',dirs_exist_ok=True)
excluded={'Profile','Gallery-old','IdleBuildMaster_BackUpThisFolder_ButDontShipItWithYourGame','BurstDebugInformation_DoNotShip'}
files=[p for p in build.rglob('*') if p.is_file() and not any(x in excluded for x in p.relative_to(build).parts) and p.suffix.lower() not in ['.pdb','.log'] and p.name not in ['PACKAGE_MANIFEST.json','save-writer.lock'] and not p.name.startswith('export-')]
manifest=build/'PACKAGE_MANIFEST.json'
manifest.write_text(json.dumps(dict(commit=subprocess.check_output(['git','rev-parse','HEAD'],cwd=root,text=True).strip(),buildSourceCommit=subprocess.check_output(['git','rev-parse','b55c9bd'],cwd=root,text=True).strip(),developmentBuild=True,files=[dict(path=p.relative_to(build).as_posix(),bytes=p.stat().st_size,sha256=hashlib.sha256(p.read_bytes()).hexdigest()) for p in sorted(files)]),indent=2),encoding='utf-8')
archive=build.parent/'IdleBuildMaster-ThreeEnemyFormation-Windows.zip'
with zipfile.ZipFile(archive,'w',zipfile.ZIP_DEFLATED,compresslevel=3) as z:
 for path in sorted(files+[manifest]):z.write(path,'IdleBuildMaster/'+path.relative_to(build).as_posix())
with zipfile.ZipFile(archive) as z:assert z.testzip() is None
digest=hashlib.sha256(archive.read_bytes()).hexdigest();archive.with_suffix('.zip.sha256').write_text(digest+'  '+archive.name+'\n',encoding='ascii')
(docs/'Verification/Package.json').write_text(json.dumps(dict(archive=str(archive),bytes=archive.stat().st_size,sha256=digest,files=len(files)+1),indent=2),encoding='utf-8')
print('Packaged',archive,archive.stat().st_size,digest)
