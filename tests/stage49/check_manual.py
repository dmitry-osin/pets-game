"""Verify a fresh manual build's actual Godot data directory without starting its world."""
import argparse
import os
from pathlib import Path
import re
import subprocess

from fixtures import load
from run import new_world


def check(build):
    if not re.fullmatch('Pets-0[.]3-Review-[a-zA-Z0-9][a-zA-Z0-9-]{0,47}', build.name):
        raise ValueError('Expected the original manual build folder name')
    profile = Path(os.environ['APPDATA']) / build.name
    if (build / 'override.cfg').exists() or (profile / 'world').exists():
        raise ValueError('Expected a clean manual release before its first play session')
    root = new_world('review')
    (root / '.pets-v23').touch()
    print('Disposable world:', root, flush=True)
    log = profile / 'logs/godot.log'
    for attempt in (1, 2):
        previous = log.stat().st_mtime_ns if log.exists() else None
        subprocess.run([build / 'Pets.exe', '--windowed', '--resolution', '1280x800',
                        '--quit-after', '150', '--', '--pets-test-root=' + str(root)],
                       cwd=build, check=True, timeout=60)
        if not log.is_file() or log.stat().st_mtime_ns == previous:
            raise RuntimeError(f'No fresh log in {profile}')
        text = log.read_text(encoding='utf-8-sig')
        if 'PETS_READY' not in text or any(s in text for s in ('ERROR:', 'WARNING:', 'Exception')):
            raise RuntimeError(f'Check {log}')
        saved = load(root / 'world/world.json')
        if saved['Version'] != 23 or saved['Life']['Egg']['Steps'] != 0:
            raise RuntimeError('Expected an intact 0.3 egg')
        if (profile / 'world').exists():
            raise RuntimeError('Manual profile unexpectedly contains a world')
        if attempt == 1:
            first = saved
        elif saved['ProfileId'] != first['ProfileId'] or saved['Revision'] < first['Revision'] or any(
                saved['Life'][k] != first['Life'][k] for k in ('Egg', 'Color', 'Preferences')):
            raise RuntimeError('Failed to reopen the test world')
        print('OK', attempt, 'version', saved['Version'], 'revision', saved['Revision'])
    print('Ready for first play:', profile)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('build', type=Path)
    check(parser.parse_args().build.resolve())
