"""Build a private release from the current checkout without installing templates."""
import argparse
import hashlib
from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[2]
SHA256 = 'f2c760514f465d963bd50a213e3f13c8eac1dd225cd2ed1985f854e80ff79cfd'


def build(godot, archive):
    version = subprocess.check_output([godot, '--version'], text=True).strip()
    if not version.startswith('4.8.stable.mono.'):
        raise ValueError(version)
    with archive.open('rb') as stream:
        if hashlib.file_digest(stream, 'sha256').hexdigest() != SHA256:
            raise ValueError('Expected official Godot 4.8 stable mono .tpz')
    work = Path(tempfile.mkdtemp(prefix='Pets-T39-build-'))
    print(work, flush=True)
    template = work / 'windows_release_x86_64.exe'
    with zipfile.ZipFile(archive) as z, template.open('xb') as out:
        with z.open('templates/' + template.name) as src:
            shutil.copyfileobj(src, out)
    for folder in ('game', 'src/Pets.Rules'):
        shutil.copytree(ROOT / folder, work / folder,
                        ignore=shutil.ignore_patterns('.godot', 'bin', 'obj', 'override.cfg'))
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
    args.add_argument('archive', type=Path)
    opt = args.parse_args()
    build(opt.godot.resolve(), opt.archive.resolve())
