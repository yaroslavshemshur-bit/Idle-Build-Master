"""Package the locally verified Windows player, excluding test saves and logs."""
from pathlib import Path
import hashlib
import json
import shutil
import subprocess
import zipfile
import sys

repo = Path(__file__).resolve().parents[2]
polish = '--release-polish' in sys.argv
enemy_art = '--enemy-art' in sys.argv
player = repo / 'Builds' / ('EnemyArt' if enemy_art else 'ReleasePolish' if polish else 'ContentExpansion')
assert (player / 'IdleBuildMaster.exe').is_file(), 'Build the Windows player first.'
(player / 'Launch-Test.cmd').write_text(
    '@echo off\ncd /d "%~dp0"\nstart "Idle Build Master" "%~dp0IdleBuildMaster.exe" --ibm-save-directory "%~dp0Profile" -logFile "%~dp0Player.log"\n',
    encoding='ascii')
(player / 'README.txt').write_text(
    'Idle Build Master — Windows test build\n\n'
    'Распакуйте всю папку и запустите Launch-Test.cmd. Не переносите один EXE.\n'
    'Отдельное сохранение находится в Profile рядом с игрой; обычные прошлые сохранения не загружаются.\n'
    'Язык и громкость меняются в настройках. Для новой игры закройте приложение и переименуйте Profile, сохранив резервную копию.\n'
    'Это локальная тестовая development-сборка. Мобильные устройства, реальные SDK/платежи и долгосрочный баланс ещё не проверены полностью.\n\n'
    'Extract the entire folder, then run Launch-Test.cmd. Do not move the EXE alone.\n'
    'A separate persistent save is created in Profile beside the game. Existing normal game saves are not loaded.\n'
    'Choose a starting power to begin. Settings include Russian/English and sound volume.\n'
    'To try a fresh run without losing the previous account, close the game and rename Profile before launching.\n'
    'This is a development build for local testing, not a published release.\n'
    'Google Play, real purchases/ads and physical mobile devices have not been validated.\n'
    'Long-horizon balance remains uncalibrated; no old-save migration is provided.\n'
    'Build notes: Docs/ContentExpansion/Reports/CE22.md and FINAL_Autonomous_Completion.md in the source repository.\n',
    encoding='utf-8')
if polish:
    (player / 'README.txt').write_text(
        'Idle Build Master — Windows Development\n\n'
        'Распакуйте папку целиком и запустите Launch-Test.cmd. Прогресс сохраняется в Profile.\n'
        'F8 открывает тестовую панель опыта и кристаллов. Введите сумму и выберите ресурс.\n'
        'Журнал диагностики находится в Profile/Diagnostics/development.log.\n'
        '100 сил, 12 улучшений и витрина кристаллов. Платежи и реклама не подключены.\n',
        encoding='utf-8')
if enemy_art:
    gallery = player / 'Gallery'
    gallery.mkdir(exist_ok=True)
    for name in ('Quarry-Roster.png', 'Pass-Roster.png', 'Citadel-Roster.png', 'Windows-Battles.jpg'):
        shutil.copyfile(repo / 'Docs/EnemyArt' / name, gallery / name)
    (player / 'README.txt').write_text(
        'Idle Build Master — противники трёх локаций\n\n'
        'Распакуйте папку целиком. Для просмотра запустите View-EnemyArt.cmd.\n'
        '2 — Железный карьер, 3 — Перевал налётчиков, 4 — Пепельная цитадель.\n'
        'single — один враг, group — плотная группа, boss — босс, pilot — обычный противник.\n'
        'fast, swarm, armored и elite — встречи соответствующих ролей.\n'
        'Например, View-EnemyArt.cmd 4 boss откроет Хранителя цитадели.\n'
        'Каждый просмотр работает в отдельной временной копии профиля.\n'
        'Для обычной игры запустите Launch-Test.cmd. Её прогресс сохраняется в Profile рядом с игрой.\n',
        encoding='utf-8')
excluded = {'Profile', 'Logs', 'MonoBleedingEdge.backup', 'BurstDebugInformation_DoNotShip', 'IdleBuildMaster_BackUpThisFolder_ButDontShipItWithYourGame'}
files = [p for p in player.rglob('*') if p.is_file() and not any(part in excluded for part in p.relative_to(player).parts)
         and p.suffix.lower() not in {'.log', '.pdb'} and p.name not in {'PACKAGE_MANIFEST.json', 'save-writer.lock'}]
records = [{'path': p.relative_to(player).as_posix(), 'bytes': p.stat().st_size,
            'sha256': hashlib.sha256(p.read_bytes()).hexdigest()} for p in sorted(files)]
manifest = player / 'PACKAGE_MANIFEST.json'
manifest.write_text(json.dumps({'packagedAtCommit': subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=repo, text=True).strip(),
                               'developmentBuild': True, 'files': records}, indent=2), encoding='utf-8')
archive = player.parent / ('IdleBuildMaster-ReleasePolish-Windows.zip' if polish else 'IdleBuildMaster-Windows-Test.zip')
if enemy_art:
    archive = player.parent / 'IdleBuildMaster-EnemyArt-Windows.zip'
with zipfile.ZipFile(archive, 'w', zipfile.ZIP_DEFLATED, compresslevel=3) as z:
    for p in sorted(files + [manifest]):
        z.write(p, 'IdleBuildMaster/' + p.relative_to(player).as_posix())
with zipfile.ZipFile(archive) as z:
    assert z.testzip() is None
digest = hashlib.sha256(archive.read_bytes()).hexdigest()
archive.with_suffix('.zip.sha256').write_text(digest + '  ' + archive.name + '\n', encoding='ascii')
print(json.dumps({'archive': str(archive), 'bytes': archive.stat().st_size, 'sha256': digest, 'files': len(files) + 1}))
