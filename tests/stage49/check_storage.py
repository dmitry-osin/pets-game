"""Exercise the exported rules and storage, then launch the game on the resulting histories."""
import argparse
from pathlib import Path
import shutil
import subprocess
import tempfile

from fixtures import load, read_world
from run import CASES, HERE, Runner, new_world


def prepare_history(stage):
    project = HERE / 'release/ReleaseChecks.csproj'
    data = stage / 'copy/data_Pets_windows_x86_64'
    build = Path(tempfile.mkdtemp(prefix='Pets-storage-')).resolve()
    print('Storage checks:', build, flush=True)
    subprocess.run(['dotnet', 'build', project, '-c', 'Release', '-p:GameData=' + str(data),
                    '--artifacts-path', build / 'artifacts', '-o', build / 'bin',
                    '-warnaserror'], check=True, timeout=120)
    subprocess.run(['dotnet', build / 'bin/ReleaseChecks.dll', data], check=True, timeout=60)
    return build / 'bin/world'


def recover(runner, source, missing):
    kind = 'missing' if missing else 'damaged'
    root = new_world('rescue49-' + kind)
    print(kind, root, flush=True)
    world = root / 'world'
    shutil.copytree(source, world)
    primary = world / 'world.json'
    if missing:
        expected = load(primary)
        primary.rename(root / 'removed.json')
    else:
        expected = load(next(world.rglob('previous-7.json')))
        primary.write_bytes(b'{damaged-primary')
        daily, = world.rglob('daily-8-*.json')
        daily.write_bytes(b'{damaged-daily')
    (root / 'expected.txt').write_text(str(expected['Revision']), encoding='ascii')
    runner.run_prepared(CASES['rescue49'], root, False)
    damaged = sorted(p.read_bytes() for p in world.rglob('damaged-*.json'))
    if damaged != ([] if missing else [b'{damaged-daily', b'{damaged-primary']):
        raise RuntimeError('Damaged data was not isolated intact')
    if read_world(root) != expected:
        raise RuntimeError('Unexpected recovery contents')
    # Reopen the already repaired world in the uninstrumented export.
    log = root / 'reopen.log'
    subprocess.run([runner.options.release.resolve() / 'Pets.exe', '--headless', '--fixed-fps', '60',
                    '--quit-after', '180', '--log-file', log, '--', '--pets-test-root=' + str(root)],
                   cwd=runner.options.release, check=True, timeout=60)
    text = log.read_text(encoding='utf-8')
    if ('PETS_READY' not in text or any(s in text for s in ('ERROR:', 'WARNING:', 'Exception'))
            or read_world(root) != expected):
        raise RuntimeError(f'Failed to reopen {kind} recovery: {log}')
    print('PASS T29', kind, 'reopened revision', expected['Revision'], flush=True)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--release', type=Path, required=True)
    options = parser.parse_args()
    checks = Runner(options)
    history = prepare_history(checks.stage)
    for absent in (False, True):
        recover(checks, history, absent)
