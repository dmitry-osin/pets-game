"""Install a fresh desktop review pair, leaving existing builds and profiles untouched."""
import argparse
import os
from pathlib import Path
import re
import shutil
import stat
import subprocess
from types import SimpleNamespace

from check_manual import check
from fixtures import load, prepare
from run import Runner, new_world, digest


def tree(build):
    profile = Path(os.environ['APPDATA']) / build.name
    runner = Runner(SimpleNamespace(godot=None, release=build, rehearsal=None))
    fixture = new_world('manual-change03')
    prepare(fixture, 'flight03', runner.seed, None)
    saved = load(fixture / 'world/world.json')
    if not ready(saved):
        raise ValueError('Expected an unconfirmed spring world at the tree')
    shutil.copytree(fixture / 'world', profile / 'world')
    for _ in range(2):
        log = profile / 'logs/godot.log'
        previous = log.stat().st_mtime_ns
        subprocess.run([build / 'Pets.exe', '--windowed', '--resolution', '1280x800',
                        '--quit-after', '180'], cwd=build, check=True, timeout=60)
        text = log.read_text(encoding='utf-8-sig')
        after = load(profile / 'world/world.json')
        if (previous == log.stat().st_mtime_ns or 'PETS_READY day=15' not in text or
                any(s in text for s in ('ERROR:', 'WARNING:', 'Exception')) or
                after['ProfileId'] != saved['ProfileId'] or not ready(after)):
            raise RuntimeError(f'Check {log}')
    print('Tree ready:', profile)


def ready(state):
    return (state['Version'] == 23 and state['Life']['Phase'] == 4 and state['Pet']['Day'] == 15
            and state['Life']['Color'] == 0 and state['Route']['Origin']['Place'] == 6
            and not state['Life'].get('Change') and state['Life']['Readiness']['Day'] == 10)


def unused(profile, *, allow_cache=False):
    # Headless import creates an empty snapshot directory even before first play.
    if not os.path.lexists(profile):
        return True
    snapshots = profile / 'objectdb_snapshots'
    for folder in (profile, snapshots):
        if not folder.is_dir() or folder.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            return False
    # The windowed checks on disposable worlds can create renderer caches.
    allowed = {'shader_cache', 'vulkan'} if allow_cache else set()
    for entry in profile.iterdir():
        if entry == snapshots:
            continue
        if entry.name not in allowed or not entry.is_dir():
            return False
        if entry.lstat().st_file_attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
            return False
    return not any(snapshots.iterdir())


def install_set(tag, packages, worlds=None):
    if not re.fullmatch('[a-zA-Z0-9][a-zA-Z0-9-]{0,39}', tag):
        raise ValueError('Invalid review tag')
    parent = Path(os.environ['LOCALAPPDATA']) / 'Pets-0.3-Review' / tag
    desktop = Path(subprocess.check_output(['powershell.exe', '-NoProfile', '-Command',
        '[Console]::OutputEncoding=[Text.Encoding]::UTF8; [Environment]::GetFolderPath("Desktop")'],
        encoding='utf-8-sig').strip())
    if not desktop.is_absolute() or not desktop.is_dir() or os.path.lexists(parent):
        raise ValueError('Expected a desktop and a new set of profiles')
    builds = [parent / ('Pets-0.3-Review-' + tag + '-' + role) for role in packages]
    links = [desktop / (label + '.lnk') for label, _ in packages.values()]
    for build in builds:
        profile = Path(os.environ['APPDATA']) / build.name
        if not unused(profile, allow_cache=worlds is not None):
            raise FileExistsError(profile)
    for path in links:
        if os.path.lexists(path):
            raise FileExistsError(path)
    for (_, source), build in zip(packages.values(), builds):
        if (source / 'override.cfg').exists():
            raise ValueError('Expected clean manual releases')
        shutil.copytree(source, build)
        for file in source.rglob('*'):
            if file.is_file() and digest(file) != digest(build / file.relative_to(source)):
                raise RuntimeError(file.name)
        check(build)
    if worlds is None:
        tree(builds[1])
        if (Path(os.environ['APPDATA']) / builds[0].name / 'world').exists():
            raise RuntimeError('Family world already exists')
    else:
        for role, build in zip(packages, builds):
            source = worlds[role] / 'world'
            target = Path(os.environ['APPDATA']) / build.name / 'world'
            shutil.copytree(source, target)
            for file in source.rglob('*'):
                if file.is_file() and digest(file) != digest(target / file.relative_to(source)):
                    raise RuntimeError(file.name)
    for build, link in zip(builds, links):
        env = dict(os.environ, PETS_BUILD=str(build), PETS_LINK=str(link))
        subprocess.run(['pwsh.exe', '-NoProfile', '-Command', """
            $ErrorActionPreference='Stop'
            $exe=Join-Path $env:PETS_BUILD 'Pets.exe'
            $shell=New-Object -ComObject WScript.Shell
            if (Test-Path -LiteralPath $env:PETS_LINK) {throw 'Already installed'}
            $tempLink=Join-Path $env:PETS_BUILD 'launch.lnk'
            if (Test-Path -LiteralPath $tempLink) {throw 'Already installed'}
            $shortcut=$shell.CreateShortcut($tempLink)
            $shortcut.TargetPath=$exe
            $shortcut.WorkingDirectory=$env:PETS_BUILD
            $shortcut.Save()
            $saved=$shell.CreateShortcut($tempLink)
            if ($saved.TargetPath -ne $exe -or $saved.Arguments) {throw 'Invalid shortcut'}
            [IO.File]::Move($tempLink,$env:PETS_LINK)
        """], env=env, check=True)
        print(link, '->', build)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('tag')
    parser.add_argument('family', type=Path)
    parser.add_argument('tree', type=Path)
    args = parser.parse_args()
    install_set(args.tag, {'Family': ('Мои гусенички 0.3', args.family),
                           'Tree': ('Дерево чудес 0.3', args.tree)})
