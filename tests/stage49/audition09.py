"""Record the actual intro and birth, optionally audition local samples."""
import argparse
from pathlib import Path
import shutil
import subprocess

from run import GAME, TESTS, new_world, passed


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', type=Path, required=True)
    parser.add_argument('--samples', type=Path)
    args = parser.parse_args()
    root = new_world('audition09')
    print(root, flush=True)
    (root / '.pets-v23').touch()
    if args.samples:
        for name in ('N06.mp3', 'N07.mp3', 'N08.mp3', 'N11.mp3', 'M02.wav'):
            shutil.copyfile(args.samples / name, root / name)
    log = root / 'test1.log'
    with (root / 'console1.log').open('wb') as stream:
        result = subprocess.run([args.godot.resolve(), '--path', GAME, '--script', TESTS / 'Audition09Checks.gd',
                                 '--windowed', '--resolution', '1280x800', '--max-fps', '60', '--quit-after', '5000',
                                 '--log-file', log, '--', f'--pets-test-root={root}'], cwd=GAME,
                                stdout=stream, stderr=subprocess.STDOUT, timeout=100)
    if not passed(result.returncode, log.read_text(encoding='utf-8', errors='replace')):
        raise RuntimeError(f'Check {log} and console1.log')
    print('OK audition09')


if __name__ == '__main__':
    main()
