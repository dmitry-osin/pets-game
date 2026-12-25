"""Create a new, isolated late-game test world without starting the transformation."""
import argparse
from pathlib import Path
from types import SimpleNamespace

from run import Runner, new_world
from fixtures import load, prepare


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument('--godot', type=Path)
    source.add_argument('--release', type=Path)
    parser.add_argument('--color', choices=('spring', 'summer', 'autumn'), default='spring')
    args = parser.parse_args()
    runner = Runner(SimpleNamespace(godot=args.godot, release=args.release, rehearsal=None))
    fixture = dict(spring='flight03', summer='mint03', autumn='amber03')[args.color]
    root = new_world('manual-change03')
    prepare(root, fixture, runner.seed, None)
    state = load(root / 'world/world.json')
    if not (root / '.pets-v23').is_file() or state['Life']['Phase'] != 4 or state['Life'].get('Change'):
        raise RuntimeError('Expected an unconfirmed choice in the isolated grove')
    print(root)


if __name__ == '__main__':
    main()
