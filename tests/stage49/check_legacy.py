"""Compare T07 gestures with the tests shipped in the finished 0.1 checkout."""
import argparse
from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile

from run import CASES, TESTS, Runner, command, new_world, passed

BASELINE = '61ae69adb1fff49b8f1bb3d4e2af2be4aaf10765'
GESTURES = ('pet07', 'carry07', 'look07', 'close07', 'catch07', 'partner07', 'plants07', 'visitors07')


def baseline(godot):
    work = Path(tempfile.mkdtemp(prefix='Pets-legacy-')).resolve()
    print('0.1', BASELINE, work, flush=True)
    package = work / 'source.zip'
    scripts = ['tests/' + CASES[name].script + 'Checks.gd' for name in GESTURES if name != 'visitors07']
    scripts.append('tests/VisitorChecks.gd')
    subprocess.run(['git', 'archive', '--format=zip', '-o', package, BASELINE, 'game', 'src/Pets.Rules',
                    'tests/AudioDrain.gd', *scripts], cwd=TESTS.parent, check=True, timeout=90)
    with zipfile.ZipFile(package) as archive:
        archive.extractall(work)
    # Run the same natural encounters on both versions, using each version's scene bindings.
    natural = Path('stage49/NaturalVisitorChecks.gd')
    (work / 'tests/stage49').mkdir()
    shutil.copyfile(TESTS / natural, work / 'tests' / natural)
    # 0.1 predates --pets-test-root and always reads user://settings.cfg.
    project = work / 'game/project.godot'
    text = project.read_text(encoding='utf-8')
    if 'config/version="0.1"' not in text or text.count('[application]') != 1 or 'custom_user_dir' in text:
        raise ValueError('Unexpected baseline')
    project.write_text(text.replace('[application]', '[application]\nconfig/use_custom_user_dir=true\n'
                                    f'config/custom_user_dir_name="{work.name}"'), encoding='utf-8')
    for label, args in [('build', ['dotnet', 'build', 'game/Pets.csproj']),
                        ('import', [godot, '--headless', '--path', 'game', '--import'])]:
        log = work / (label + '.log')
        with log.open('wb') as stream:
            subprocess.run(args, cwd=work, stdout=stream, stderr=subprocess.STDOUT, check=True, timeout=360)
        if any(s in log.read_text(encoding='utf-8', errors='replace') for s in ('ERROR:', 'WARNING:', ': warning ')):
            raise RuntimeError(f'Check {log}')
    return work


def compare(options):
    godot = options.godot.resolve()
    work = baseline(godot)
    runner = Runner(options)
    errors = []
    for name in GESTURES:
        case = CASES[name]
        root = new_world('legacy-' + name)
        script = work / 'tests' / (case.script + 'Checks.gd')
        args = [godot, '--path', work / 'game', '--script', script, *command(case, root, 1, case.window)]
        with (root / 'console.log').open('wb') as out:
            result = subprocess.run(args, stdout=out, stderr=subprocess.STDOUT, timeout=120)
        log = root / 'test1.log'
        ok = log.exists() and passed(result.returncode, log.read_text(encoding='utf-8', errors='replace'))
        print('0.1', name, 'OK' if ok else 'FAIL', log, flush=True)
        if not ok:
            errors.append('0.1/' + name)
        try:
            runner.run(case, case.window)
        except RuntimeError as error:
            print(error)
            errors.append('0.2/' + name)
    if errors:
        raise RuntimeError('Failed checks: ' + ', '.join(errors))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--godot', type=Path, required=True)
    parser.add_argument('--release', type=Path, required=True)
    parser.set_defaults(rehearsal=None)
    compare(parser.parse_args())
