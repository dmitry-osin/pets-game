"""Prepare an isolated free flight with a known reward history for a manual playthrough."""
import argparse
from pathlib import Path
from types import SimpleNamespace

from run import Runner, new_world
from fixtures import load, prepare


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', type=Path, required=True)
    parser.add_argument('--case', choices=('first', 'ninth', 'direct', 'evening', 'full'), default='first')
    args = parser.parse_args()
    runner = Runner(SimpleNamespace(godot=args.godot, release=None, rehearsal=None))
    fixture, count = {'first': ('grant03', 0), 'ninth': ('boxes03', 8), 'direct': ('direct03', 9),
                      'evening': ('place03', 10), 'full': ('limit03', 24)}[args.case]
    root = new_world('manual-reward03')
    prepare(root, fixture, runner.seed, None)
    state = load(root / 'world/world.json')
    if (not (root / '.pets-v23').is_file() or state['Life']['Phase'] != 12
            or len(state['Life']['Rewards']['Grants']) != count):
        raise RuntimeError('Expected free flight in a marked test world')
    print(root)


if __name__ == '__main__':
    main()
