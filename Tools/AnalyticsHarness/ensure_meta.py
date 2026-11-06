from pathlib import Path
import uuid

root = Path(__file__).resolve().parents[2]
scripts = root / 'Unity Project [Idle build master]/IdleRPGBuildMaster/Assets/Project/Scripts'
owned = [scripts / p for p in ('Analytics', 'Application/Telemetry', 'Infrastructure/Analytics')]
paths = [scripts / 'Presentation/AnalyticsHost.cs', scripts / 'Presentation/GameRoot.Analytics.cs']
for folder in owned:
    paths.append(folder)
    paths.extend(p for p in folder.rglob('*') if p.is_dir() or p.suffix in ('.cs', '.asmdef', '.xml'))
for path in paths:
    meta = Path(str(path) + '.meta')
    if meta.exists():
        continue
    header = f'fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\n'
    if path.is_dir():
        body = 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    elif path.suffix == '.asmdef':
        body = 'AssemblyDefinitionImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    elif path.suffix == '.xml':
        body = 'TextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    else:
        body = 'MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    meta.write_text(header + body, encoding='utf-8')
print('Unity metadata present for all owned analytics assets')
