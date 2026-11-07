"""Import Unity package payloads with their original GUID metadata, without a UI dialog."""
import argparse
import pathlib
import tarfile

parser = argparse.ArgumentParser()
parser.add_argument('project', type=pathlib.Path)
parser.add_argument('packages', nargs='+', type=pathlib.Path)
args = parser.parse_args()
root = args.project.resolve()
for package in args.packages:
    count = 0
    with tarfile.open(package, 'r:gz') as archive:
        members = {m.name: m for m in archive.getmembers() if m.isfile()}
        for name, member in members.items():
            if not name.endswith('/pathname'):
                continue
            path = archive.extractfile(member).read().decode('utf-8').strip()
            target = (root / path).resolve()
            if not path.startswith('Assets/') or not target.is_relative_to(root / 'Assets'):
                raise ValueError(f'Unsafe package path: {path}')
            prefix = name.rsplit('/', 1)[0]
            payload = members.get(prefix + '/asset')
            if payload:
                target.parent.mkdir(parents=True, exist_ok=True)
                data = archive.extractfile(payload).read()
                if target.exists() and target.read_bytes() != data:
                    raise ValueError(f'Refusing different existing asset: {path}')
                target.write_bytes(data)
            else:
                target.mkdir(parents=True, exist_ok=True)
            meta = members.get(prefix + '/asset.meta')
            if meta:
                data = archive.extractfile(meta).read()
                metadata = pathlib.Path(str(target) + '.meta')
                if metadata.exists() and metadata.read_bytes() != data:
                    raise ValueError(f'Refusing different existing metadata: {path}')
                metadata.write_bytes(data)
            count += 1
    print(f'{package.name}: {count} assets imported with original metadata')
