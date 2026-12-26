"""Run named checks against a built Godot project or an isolated Windows export."""
import argparse
from dataclasses import replace
from functools import cache
import hashlib
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

from cases import ACTIVE, CASES, LEGACY
from lifecycle import verify_route
from fixtures import fingerprints, prepare, verify_import

HERE = Path(__file__).resolve().parent
TESTS = HERE.parent
GAME = TESTS.parent / 'game'


def passed(code, log):
    errors = r'ERROR:|FAIL\b|Exception|WARNING:|failures=[1-9]'
    return (code == 0 and not re.search(errors, log)
            and bool(re.search(r'\bfailures=0\b|^PASS ', log, re.MULTILINE)))


def new_world(name, directory=None):
    root = Path(tempfile.mkdtemp(prefix=f'Pets-test-{name}-', dir=directory)).resolve()
    (root / '.pets-test').touch()
    return root


def script_for(case, tests=TESTS):
    return tests / (case.script + 'Checks.gd')


def command(case, root, index, view):
    limit = '50000' if case.script == 'Lifecycle' else '24000'
    args = ['--windowed', '--resolution', '1280x800']
    if not view:
        args += ['--headless']
    elif case.name not in ('window44', 'window44-active03'):
        args += ['--disable-vsync', '--audio-driver', 'Dummy']
    args += ['--max-fps' if case.name in ('window44', 'window44-active03', 'focus49', 'focus03') else '--fixed-fps',
             '120' if case.name == 'walk120' else '60', '--quit-after', limit,
             '--log-file', str(root / f'test{index}.log'), '--', f'--pets-test-root={root}']
    if case.name == 'skip01':
        args.append(args[-1])  # StorageRoot rejects duplicate flags for the no-storage check.
    return args


def digest(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def prepare_release(source):
    files = ('Pets.exe', 'Pets.pck', 'data_Pets_windows_x86_64/Pets.dll',
             'data_Pets_windows_x86_64/Pets.Rules.dll')
    if (source / 'override.cfg').exists() or not all((source / p).is_file() for p in files):
        raise ValueError('Expected a clean Windows x64 release folder')
    stage = Path(tempfile.mkdtemp(prefix='Pets-stage49-')).resolve()
    print('Copy', stage, flush=True)
    shutil.copytree(source, stage / 'copy')
    for name in files:
        sha = digest(stage / 'copy' / name)
        if sha != digest(source / name):
            raise ValueError('Release changed during copy')
        print(name, sha)
    (stage / 'blank.tscn').write_text('[gd_scene format=3]\n\n[node name="Empty" type="Node"]\n')
    tests = stage / 'tests'
    (tests / 'stage49').mkdir(parents=True)
    # Godot resolves these relative preloads even when capture is disabled.
    for helper in ('flight/Wings.gd', 'nest/Opening.gd'):
        (tests / helper).parent.mkdir(exist_ok=True)
        shutil.copyfile(TESTS / helper, tests / helper)
    for path in [*TESTS.glob('*.gd'), *HERE.glob('*.gd')]:
        text = path.read_text(encoding='utf-8-sig')
        if path.parent == TESTS:
            text = text.replace('extends SceneTree', 'extends "stage49/export_base.gd"')
            text = text.replace('.finish(self)', '.finish(tree49)')
        (tests / path.relative_to(TESTS)).write_text(text, encoding='utf-8')
    return stage


def configure(stage, case):
    script = script_for(case, stage / 'tests')
    (stage / 'copy/override.cfg').write_text(
        f'[application]\nrun/main_scene="{stage.as_posix()}/blank.tscn"\n'
        '[display]\nwindow/size/mode=0\n'
        f'[autoload]\nRunner49="*{stage.as_posix()}/tests/stage49/bridge.gd"\n'
        f'[stage49]\ncheck="{script.as_posix()}"\n', encoding='utf-8')


class Runner:
    def __init__(self, options):
        self.options = options
        self.stage = prepare_release(options.release.resolve()) if options.release else None

    @cache
    def seed(self, name):
        # Only the first Pantry launch is needed. A completed trip includes re-entry.
        case = CASES[name]
        return self.run(replace(case, runs=1) if name == 'orchard21' else case, False)

    def run(self, case, view):
        root = new_world(case.name)
        print(case.name, root, flush=True)
        prepare(root, case.fixture, self.seed, self.options.rehearsal)
        return self.run_prepared(case, root, view)

    def run_prepared(self, case, root, view):
        if not (root / '.pets-test').is_file() or root.parent != Path(tempfile.gettempdir()).resolve():
            raise ValueError('Expected a marked temporary world')
        if case.name in ('bad49', 'guard03'):
            before = fingerprints(root)
        if self.stage:
            configure(self.stage, case)
            cwd = self.stage / 'copy'
            launch = [cwd / 'Pets.exe']
        else:
            cwd = GAME
            launch = [self.options.godot.resolve(), '--path', GAME, '--script', script_for(case)]
        for index in range(1, case.runs + 1):
            log = root / f'test{index}.log'
            console = root / f'console{index}.log'
            with console.open('wb') as stream:
                proc = subprocess.run(launch + command(case, root, index, view), cwd=cwd,
                                      stdout=stream, stderr=subprocess.STDOUT,
                                      timeout=900 if case.script == 'Lifecycle' else 150)
            text = log.read_text(encoding='utf-8', errors='replace') if log.exists() else ''
            if not passed(proc.returncode, text):
                raise RuntimeError(f'{case.name} launch {index}, exit {proc.returncode}: {log}, {console}')
            if case.fixture.startswith('active03') and index == 1:
                (root / '.first-active').unlink()
            if case.name in ('import03', 'store03'):
                verify_import(root)
            if case.name == 'store03' and index == 1:
                primary = root / 'world/world.json'
                shutil.copyfile(primary, root / 'expected.json')
                primary.write_bytes(b'{interrupted')
            print(f'  OK {case.name} {index}/{case.runs}', flush=True)
        if case.script == 'Lifecycle':
            verify_route(root, case.name)
        if case.name in ('bad49', 'guard03') and fingerprints(root) != before:
            raise RuntimeError('Damaged saves were overwritten')
        return root


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    source = parser.add_mutually_exclusive_group()
    source.add_argument('--godot', type=Path)
    source.add_argument('--release', type=Path)
    parser.add_argument('--list', action='store_true')
    group = parser.add_mutually_exclusive_group()
    group.add_argument('--legacy', action='store_true', help='Limit --suite to the original 0.2 cases')
    group.add_argument('--active', action='store_true', help='Repeat interactions on an active 0.3 world')
    parser.add_argument('--suite', action='store_true',
                        help='Run all headless cases, or all window cases with --view. Report all failures.')
    parser.add_argument('--view', action='store_true', help='Use a real window for requested cases')
    parser.add_argument('--rehearsal', type=Path, help='Completed T39 root for rescueart49')
    parser.add_argument('names', nargs='*')
    args = parser.parse_args()
    if args.list:
        for name, case in sorted(CASES.items()):
            print(f'{name:24} {case.runs}x {case.script} {case.fixture}',
                  '--view' if case.window else '')
        return
    if (args.legacy or args.active) and not args.suite:
        parser.error('--legacy and --active require --suite')
    if args.suite:
        if args.names:
            parser.error('Choose --suite or a list of names')
        if not args.active and not args.view and not args.rehearsal:
            parser.error('The headless suite requires --rehearsal for rescueart49')
        selected = ACTIVE if args.active else LEGACY if args.legacy else CASES
        args.names = [name for name in CASES if name in selected and CASES[name].window == args.view]
    if not (args.godot or args.release) or not args.names:
        parser.error('Choose --godot or --release and one or more names from --list')
    for name in args.names:
        if name not in CASES:
            parser.error('Unknown case: ' + name)
        if CASES[name].window and not args.view:
            parser.error(name + ' requires --view')
        if name == 'skip01' and args.view:
            parser.error('skip01 requires headless mode')
    failures = []
    try:
        runner = Runner(args)
        for name in args.names:
            try:
                runner.run(CASES[name], args.view)
            except (RuntimeError, OSError, ValueError, subprocess.TimeoutExpired) as exc:
                if not args.suite:
                    raise
                print(f'FAIL {name}: {exc}', flush=True)
                failures.append(name)
    except (OSError, RuntimeError, ValueError, subprocess.TimeoutExpired) as exc:
        parser.exit(1, f'FAIL {exc}\n')
    if args.suite:
        print(f'Passed {len(args.names)-len(failures)}/{len(args.names)} cases', flush=True)
        if failures:
            parser.exit(1, 'Failed cases: ' + ', '.join(failures) + '\n')


if __name__ == '__main__':
    main()
