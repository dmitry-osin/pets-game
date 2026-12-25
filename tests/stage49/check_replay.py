"""Play different branches from one unchanged day-15 snapshot on a disposable export."""
import argparse
from dataclasses import replace
from pathlib import Path
from types import SimpleNamespace

from fixtures import load
from run import CASES, Runner, digest, new_world


def hashes(folder):
    return {p.relative_to(folder): digest(p) for p in folder.rglob('*') if p.is_file()}


def check(release, backup):
    from replay_change import copy_start

    before = hashes(backup)
    runner = Runner(SimpleNamespace(release=release, godot=None, rehearsal=None))
    for branch, name in enumerate(('shell03', 'dew03', 'star03'), 1):
        root = new_world(name)
        print(name, root, flush=True)
        copy_start(backup, root)
        world = root / 'world'
        if hashes(world) != before or load(world / 'world.json')['Life'].get('Change'):
            raise RuntimeError('Expected the original world with no selection')
        # Exit during the first cocoon, then complete each of the other branches.
        runner.run_prepared(replace(CASES[name], runs=1), root, False)
        life = load(world / 'world.json')['Life']
        if life['Change']['Branch'] != branch or life['Phase'] < (6 if branch == 1 else 12):
            raise RuntimeError('Expected a new branch decision')
        if hashes(backup) != before:
            raise RuntimeError('Source snapshot changed')
        try:
            copy_start(backup, root)
        except FileExistsError:
            continue
        raise RuntimeError('Reused a previously played world')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('release', type=Path)
    parser.add_argument('backup', type=Path)
    args = parser.parse_args()
    check(args.release, args.backup)
