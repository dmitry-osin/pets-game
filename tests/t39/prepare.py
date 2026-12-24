"""Build a private release from the current checkout without installing templates."""
import argparse
import hashlib
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
SHA256 = 'f2c760514f465d963bd50a213e3f13c8eac1dd225cd2ed1985f854e80ff79cfd'
WINDOWS_SHA256 = 'd5d52e21721b9e49ad3ce770e65fe28b280daebc5b13c8cd29f396d522c0d60b'


def isolate(project, tag, appdata):
    if not re.fullmatch('[a-zA-Z0-9][a-zA-Z0-9-]{0,47}', tag):
        raise ValueError('Use a short alphanumeric review tag, optionally with hyphens')
    profile = appdata / ('Pets-0.2-Review-' + tag)
    if os.path.lexists(profile):
        raise ValueError('Review profile already exists. Use a fresh tag for a new build.')
    text = project.read_text(encoding='utf-8')
    if (text.count('[application]') != 1 or 'config/version="0.2"' not in text
            or 'custom_user_dir' in text):
        raise ValueError('Review project version and user directory settings')
    settings = ('[application]\n\nconfig/use_custom_user_dir=true\n'
                f'config/custom_user_dir_name="{profile.name}"')
    project.write_text(text.replace('[application]', settings), encoding='utf-8')
    return profile


def prepare_template(source, target):
    with source.open('rb') as stream:
        digest = hashlib.file_digest(stream, 'sha256').hexdigest()
        if digest == WINDOWS_SHA256:
            stream.seek(0)
            with target.open('xb') as out:
                shutil.copyfileobj(stream, out)
        elif digest == SHA256:
            with zipfile.ZipFile(stream) as z, z.open('templates/' + target.name) as src:
                with target.open('xb') as out:
                    shutil.copyfileobj(src, out)
        else:
            raise ValueError('Expected Godot 4.8 stable mono .tpz or its Windows x64 release template')
    with target.open('rb') as stream:
        if hashlib.file_digest(stream, 'sha256').hexdigest() != WINDOWS_SHA256:
            raise ValueError('Unexpected Windows x64 release template')


def build(godot, archive, manual=None):
    version = subprocess.check_output([godot, '--version'], text=True).strip()
    if not version.startswith('4.8.stable.mono.'):
        raise ValueError(version)
    work = Path(tempfile.mkdtemp(prefix='Pets-T39-build-'))
    print(work, flush=True)
    template = work / 'windows_release_x86_64.exe'
    prepare_template(archive, template)
    for folder in ('game', 'src/Pets.Rules'):
        shutil.copytree(ROOT / folder, work / folder,
                        ignore=shutil.ignore_patterns('.godot', 'bin', 'obj', 'override.cfg'))
    if manual is not None:
        profile = isolate(work / 'game/project.godot', manual, Path(os.environ['APPDATA']))
        print('Manual profile:', profile, flush=True)
    preset = work / 'game/export_presets.cfg'
    text = preset.read_text(encoding='utf-8')
    section = '[preset.0.options]'
    if text.count(section) != 1 or 'custom_template/release' in text:
        raise ValueError('Review Windows export preset')
    preset.write_text(text.replace(section, section + f'\ncustom_template/release="{template.as_posix()}"'),
                      encoding='utf-8')
    release = work / 'release'
    release.mkdir()
    engine = [godot, '--headless', '--path', 'game']
    for name, command in [
        ('build', ['dotnet', 'build', 'game/Pets.csproj']),
        ('import', engine + ['--import']),
        ('export', engine + ['--export-release', 'Windows x64', release / 'Pets.exe'])
    ]:
        log = work / (name + '.log')
        with log.open('wb') as out:
            result = subprocess.run(command, cwd=work, stdout=out, stderr=subprocess.STDOUT, timeout=360)
        lines = log.read_text(encoding='utf-8', errors='replace').splitlines()
        issues = [s for s in lines if 'ERROR:' in s or 'WARNING:' in s or ': warning ' in s]
        if result.returncode or issues:
            raise RuntimeError(f'{log}\n' + '\n'.join(issues[:6] + lines[-6:]))
        print(name, 'OK', flush=True)
    for name in ('Pets.exe', 'Pets.pck'):
        if not (release / name).stat().st_size:
            raise ValueError(name)
    print(release)


if __name__ == '__main__':
    args = argparse.ArgumentParser()
    args.add_argument('godot', type=Path)
    args.add_argument('archive', type=Path, help='Official .tpz or extracted windows_release_x86_64.exe')
    args.add_argument('--manual', metavar='TAG', help='Use a separate persistent Windows review profile')
    opt = args.parse_args()
    build(opt.godot.resolve(), opt.archive.resolve(), opt.manual)
