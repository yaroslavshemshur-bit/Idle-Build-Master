"""Package the verified November 7 Development players without including profiles."""
import hashlib,json,sys,zipfile,shutil
from pathlib import Path
repo=Path(__file__).resolve().parents[2]
output=Path(sys.argv[2]).resolve() if len(sys.argv)>2 else repo/'Builds/Development-Nov07'
def sha(path):
    with path.open('rb') as stream:return hashlib.file_digest(stream,'sha256').hexdigest()
def record(path,**extra):return dict(file=path.name,bytes=path.stat().st_size,sha256=sha(path),**extra)
def verify_zip(path):
    with zipfile.ZipFile(path) as archive:
        bad=archive.testzip()
        if bad:raise RuntimeError('Corrupt ZIP entry: '+bad)
        return len(archive.infolist())
mode=sys.argv[1]
platform='StandaloneWindows64' if mode=='windows' else 'Android'
verification=json.loads((output/(platform+'.BuildVerification.json')).read_text(encoding='utf-8-sig'))
assert verification['success'],verification
player=Path(verification['outputPath'])
if mode=='windows':
    folder=player.parent
    for suffix in ['', '-Profile-1','-Profile-2','-Profile-3']:
        profile='Profile'+suffix.replace('-Profile','')
        launcher=folder/('Launch-Development'+suffix+'.cmd')
        launcher.write_bytes(('@echo off\r\ncd /d "%~dp0"\r\nstart "" "%~dp0'+player.name+'" --ibm-save-directory "%~dp0'+profile+'" -logFile "%~dp0Player'+suffix+'.log"\r\n').encode('ascii'))
    (folder/'README.txt').write_text('Reborn Stronger: Idle RPG — Windows x64 Development\nExtract the whole archive, then run Launch-Development.cmd.\nIt uses an isolated Profile folder next to the EXE.\nAlternative launchers use separate Profile-1/2/3 folders.\nSource dev: '+verification['sourceCommit']+'\n',encoding='utf-8')
    artifact=output/'RebornStronger-Windows-Development.zip'
    with zipfile.ZipFile(artifact,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as archive:
        for file in sorted(folder.rglob('*')):
            if file.is_file():archive.write(file,Path('RebornStronger-Windows-Development')/file.relative_to(folder))
    count=verify_zip(artifact)
    unity=Path('W:/UNity Editor/6000.6.5f1/Editor/Data/PlaybackEngines/WindowsStandaloneSupport/Variations/win64_player_development_mono/UnityPlayer.dll')
    assert sha(folder/'UnityPlayer.dll')==sha(unity),'Unexpected Unity player variant'
    result=record(artifact,zipEntries=count,zipCrc='OK',unityDevelopmentMono=True)
else:
    artifact=output/'RebornStronger-Android-Development.apk'
    shutil.copy2(player,artifact)
    count=verify_zip(artifact)
    result=record(artifact,zipEntries=count,zipCrc='OK')
result.update(sourceCommit=verification['sourceCommit'],buildErrors=verification['totalErrors'],buildWarnings=verification['totalWarnings'],buildSeconds=verification['seconds'])
(output/(mode+'.PackageVerification.json')).write_text(json.dumps(result,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps(result,ensure_ascii=False,indent=2))
