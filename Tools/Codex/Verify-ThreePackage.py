from pathlib import Path
import hashlib,json,zipfile
root=Path(__file__).resolve().parents[2]
archive=root/'Builds/IdleBuildMaster-ThreeEnemyFormation-Windows.zip'
target=root/'Builds/ThreeEnemyFormation-Unpacked-b55c9bd'
target.mkdir(exist_ok=False)
with zipfile.ZipFile(archive) as z:
 for info in z.infolist():
  resolved=(target/info.filename).resolve()
  assert resolved.is_relative_to(target.resolve()),info.filename
 z.extractall(target)
build=target/'IdleBuildMaster'
manifest=json.loads((build/'PACKAGE_MANIFEST.json').read_text())
for file in manifest['files']:
 path=build/file['path'];assert path.stat().st_size==file['bytes']
 assert hashlib.sha256(path.read_bytes()).hexdigest()==file['sha256'],file['path']
out=root/'Docs/ThreeEnemyFormation/Verification/Unpacked.json'
out.write_text(json.dumps(dict(directory=str(build),filesVerified=len(manifest['files']),sha256=hashlib.sha256(archive.read_bytes()).hexdigest(),buildSourceCommit=manifest['buildSourceCommit']),indent=2),encoding='utf-8')
print('All unpacked files match the manifest:',len(manifest['files']),build)
