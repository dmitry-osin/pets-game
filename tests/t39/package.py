"""Audit a local unencrypted 4.8 Windows export before a manual or offline run."""
import argparse
import os
from pathlib import Path
import struct


def inspect(release):
    files = [path for path in release.rglob('*') if path.is_file()]
    roots = [Path.home(), Path(__file__).resolve().parents[2], release.resolve().parent]
    patterns = {variant.encode(enc) for path in roots for variant in (str(path), path.as_posix())
                for enc in ('utf-8','utf-16-le')}
    for file in files:
        if file.suffix.lower() in ('.pdb', '.cs', '.gd', '.cfg', '.godot') or file.name == 'world.json':
            raise ValueError(f'Unexpected file {file.name}')
        if file.name in ('Pets.pck', 'Pets.dll', 'Pets.Rules.dll'):
            data = file.read_bytes()
            if any(pattern in data for pattern in patterns):
                raise ValueError(f'Local path in {file.name}')
    sources = []
    with (release / 'Pets.pck').open('rb') as pack:
        if pack.read(8) != b'GDPC\x04\x00\x00\x00':
            raise ValueError('Expected Godot pack v4')
        pack.seek(32)
        pack.seek(struct.unpack('<Q', pack.read(8))[0])
        entries, = struct.unpack('<I', pack.read(4))
        for _ in range(entries):
            size, = struct.unpack('<I', pack.read(4))
            if not 0 < size < 4096:
                raise ValueError('Invalid entry length')
            name = pack.read(size).rstrip(b'\0').decode()
            _, length = struct.unpack('<QQ', pack.read(16))
            pack.seek(20, os.SEEK_CUR)
            if name.endswith('.cs'):
                sources.append(length)
            if name.startswith('tests/') or name.endswith(('.gd', 'override.cfg', 'world.json')):
                raise ValueError('Unexpected pack entry ' + name)
    if not sources or set(sources) != {1}:
        raise ValueError('Check C# source placeholders')
    print(len(files), 'files,', entries, 'entries,', len(sources), 'one-byte C# placeholders')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('release', type=Path)
    inspect(parser.parse_args().release)
