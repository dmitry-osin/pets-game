"""Prepare the three late acceptance scenarios in separate permanent Windows profiles."""
import argparse
from dataclasses import replace
from pathlib import Path
import shutil
import subprocess
from types import SimpleNamespace
import uuid

from fixtures import load, prepare, read_world, verify_import
from review03 import install_set
from run import CASES, Runner, digest, new_world


def artwork(root, state):
    ids = state['Catalog']['Originals']
    if len(set(ids)) != 5 or len(ids) != 5:
        raise ValueError('Expected five different originals')
    return {key: digest(root / 'world/art' / (uuid.UUID(key).hex + '.original'))
            for key in ids}


def verify_start(build, probe, initial):
    for attempt in (1, 2):
        log = probe / f'start{attempt}.log'
        subprocess.run([build / 'Pets.exe', '--headless', '--fixed-fps', '60', '--quit-after', '180',
                        '--log-file', log, '--', '--pets-test-root=' + str(probe)],
                       cwd=build, timeout=60, check=True)
        text = log.read_text(encoding='utf-8-sig')
        after = load(probe / 'world/world.json')
        if ('PETS_READY' not in text or any(s in text for s in ('ERROR:', 'WARNING:', 'Exception'))
                or after['Version'] != 23 or after['ProfileId'] != initial['ProfileId']):
            raise RuntimeError(f'Check {log}')
        if initial['Version'] == 22:
            verify_import(probe)
        elif after['Life'] != initial['Life']:
            raise RuntimeError('Unexpected change before Continue')
        print('  OK launch', attempt, flush=True)


def scenario(role, build, view):
    # Independent runners keep the seed profile IDs distinct.
    runner = Runner(SimpleNamespace(godot=None, release=build, rehearsal=None))
    if role == 'Art':
        source = runner.run(replace(CASES['album39'], runs=1), False)
        initial = read_world(source)
        originals = artwork(source, initial)
        name = 'legacybook03' if initial['Audio']['Master']['Muted'] else 'legacybook03-voice'
    else:
        source = new_world('review-' + role)
        prepare(source, 'buds9' if role == 'Stories' else 'reviewgifts03', runner.seed, None)
        initial = load(source / 'world/world.json')
        life = initial['Life']
        if (life['Story']['Generation'] != 10 or life['Phase'] != (4 if role == 'Stories' else 13)
                or [g['Item'] for g in life['Rewards']['Grants']] != list(range(1, 10))):
            raise ValueError('Expected nine completed generations and all gifts')
        for grant in life['Rewards']['Grants']:
            stem = grant['Ending']
            for ext in ('.ending', '.backup'):
                if digest(source / 'world/stories' / (stem + ext)).upper() != stem:
                    raise ValueError('Bad story archive')
        name = 'buds9' if role == 'Stories' else 'direct03'
    probe = new_world(name)
    print(role, 'test copy', probe, flush=True)
    (probe / '.pets-v23').touch()
    shutil.copytree(source / 'world', probe / 'world')
    if role == 'Art':
        shutil.copyfile(source / 'world/world.json', probe / 'reference.json')
    verify_start(build, probe, initial)
    runner.run_prepared(replace(CASES[name], runs=1), probe, view)
    after = load(probe / 'world/world.json')
    if role == 'Art':
        verify_import(probe)
        if artwork(probe, after) != originals:
            raise RuntimeError('Drawings changed after import')
    if role == 'Gifts':
        grants = after['Life']['Rewards']['Grants']
        if len(grants) != 10 or grants[-1]['Item'] != 9:
            raise RuntimeError('Expected a second fairy flower')
    return source


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('tag')
    for role in ('art', 'stories', 'gifts'):
        parser.add_argument(role, type=Path)
    parser.add_argument('--view', action='store_true')
    parser.add_argument('--check-only', action='store_true')
    args = parser.parse_args()
    packages = {'Art': ('Рисунки 0.2 → 0.3', args.art.resolve()),
                'Stories': ('Девять историй 0.3', args.stories.resolve()),
                'Gifts': ('Все подарки 0.3', args.gifts.resolve())}
    worlds = {key: scenario(key, path, args.view) for key, (_, path) in packages.items()}
    if len({load(root / 'world/world.json')['ProfileId'] for root in worlds.values()}) != len(worlds):
        raise RuntimeError('Expected independent worlds')
    if not args.check_only:
        install_set(args.tag, packages, worlds)


if __name__ == '__main__':
    main()
