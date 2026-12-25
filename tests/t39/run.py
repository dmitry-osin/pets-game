"""Run an isolated copy of a Windows x64 export. Never touch the live profile."""
import argparse
import csv
import ctypes
from ctypes import wintypes
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time

from metrics import frames, verdict, nearest_sample, interval_group, verify_egg

HERE = Path(__file__).resolve().parent


class Counters(ctypes.Structure):
    _fields_ = [('size', wintypes.DWORD), ('faults', wintypes.DWORD)] + [
        (key, ctypes.c_size_t) for key in
        'peak working peak_page page peak_nonpage nonpage pagefile peak_pagefile private'.split()]


def sample(process):
    counters = Counters()
    counters.size = ctypes.sizeof(counters)
    if not ctypes.windll.psapi.GetProcessMemoryInfo(
            wintypes.HANDLE(int(process._handle)), ctypes.byref(counters), counters.size):
        raise ctypes.WinError()
    return [counters.working, counters.private, counters.peak]


def report(folder, mode, ok):
    data = {}
    slow = []
    last = None
    with (folder / 'frames.csv').open() as stream:
        for row in csv.DictReader(stream):
            last = row
            us = int(row['us'])
            if us <= 0:
                continue
            for key in {'total', row['section'], row['phase'], interval_group(row['phase'])}:
                data.setdefault(key, []).append(us)
            if us > 33330:
                slow.append(row)
    if not last or not data:
        raise RuntimeError('No measurements')
    active = float(last['active'])
    days, laps = int(last['days']), int(last['laps'])
    result = dict(mode=mode, completed=ok, active=active, mornings=days, laps=laps,
                  eligible=verdict(mode, active, days, laps, ok),
                  timings={k: frames(v) for k, v in data.items()}, slow_frames=slow)
    with (folder / 'memory.csv').open() as stream:
        samples = list(csv.DictReader(stream))
    if samples:
        result['peaks_bytes'] = {key: max(int(r[key]) for r in samples)
                                 for key in ('working', 'private', 'peak')}
    with (folder / 'events.csv').open() as stream:
        events = list(csv.DictReader(stream))
    result['checkpoints'] = []
    for event in events:
        if samples:
            nearest, delta = nearest_sample(samples, event)
            event.update({k: nearest[k] for k in ('working', 'private')})
            event['offset_ms'] = delta
        result['checkpoints'].append(event)
    (folder / 'summary.json').write_text(json.dumps(result, indent=2))
    print(mode, 'completed', ok, 'active', active, 'mornings', days, 'laps', laps, flush=True)
    if mode in ('smoke', 'full'):
        print(result['timings']['total'])
    return ok and (mode != 'full' or result['eligible'])


def finish_route(folder, mode, ok):
    if not all((folder / name).is_file() for name in ('frames.csv', 'events.csv', 'memory.csv')):
        return False
    return report(folder, mode, ok)


def configure(folder, mode, case=None, *, fresh_profile=False):
    if fresh_profile and mode != 'smoke':
        raise ValueError('Use --fresh-profile only with smoke')
    game = folder / 'copy'
    device = case.device() if case else {
        'Display': dict(Mode=1, Width=1280, Height=800),
        'Graphics': dict(Fps=60, VSync=False, Shadows=2, Blur=True)}
    (folder / 'device.cfg').write_text(json.dumps(device))
    if mode == 'startup':
        return
    script = game / 'route.gd'
    shutil.copyfile(HERE / 'route.gd', script)
    if case:
        script = game / 'display.gd'
        shutil.copyfile(HERE / 'display.gd', script)
    stretch = 'viewport' if not case or case.scaled else 'disabled'
    profile = ('[application]\nconfig/use_custom_user_dir=true\n'
               f'config/custom_user_dir_name="{folder.name}"\n') if fresh_profile else ''
    (game / 'override.cfg').write_text(
        profile + '[display]\nwindow/size/mode=0\nwindow/stretch/mode="' + stretch + '"\n'
        '[autoload]\nT39="*' + script.as_posix() + '"\n'
        '[t39]\nmode="' + mode + '"\n', encoding='utf-8')


def launch(release, mode, case=None, *, fresh_profile=False):
    if (mode == 'display') != (case is not None):
        raise ValueError('Pass a display case only for display mode')
    if not all((release / name).is_file() for name in ('Pets.exe', 'Pets.pck')):
        raise ValueError('Expected the release directory from prepare.py')
    if (release / 'override.cfg').exists():
        raise ValueError('Expected a clean export')
    folder = Path(tempfile.mkdtemp(prefix='Pets-test-t39-')).resolve()
    print(folder, flush=True)
    (folder / '.pets-test').touch(exist_ok=False)
    (folder / '.pets-v23').touch(exist_ok=False)
    game = folder / 'copy'
    shutil.copytree(release, game)
    configure(folder, mode, case, fresh_profile=fresh_profile)
    if fresh_profile:
        profile = Path(os.environ['APPDATA']) / folder.name
        if profile.exists():
            raise RuntimeError('Expected an unused Godot profile')
    headless = mode in ('rehearse', 'startup')
    args = [game / 'Pets.exe']
    if headless:
        args += ['--headless', '--fixed-fps', '60']
    if mode == 'startup':
        args += ['--quit-after', '300']
    with (game / 'Pets.pck').open('rb') as pck:
        (folder / 'pck.sha256').write_text(hashlib.file_digest(pck, 'sha256').hexdigest())
    previous = None
    if (folder / 'world').exists():
        raise RuntimeError('Expected an unused world before launch')
    for attempt in range(2 if mode == 'startup' else 1):
        log = folder / f'engine{attempt}.log'
        command = args + ['--log-file', log, '--', '--pets-test-root=' + str(folder)]
        timeout = {'startup': 60, 'rehearse': 180, 'smoke': 120, 'full': 3900,
                   'display': 300 if case and case.fps != 60 else 120}[mode]
        with (folder / 'memory.csv').open('w', newline='') as stream:
            writer = csv.writer(stream)
            writer.writerow(['epoch_ms', 'working', 'private', 'peak'])
            start = time.monotonic()
            with subprocess.Popen(command, cwd=game) as process:
                try:
                    while process.poll() is None:
                        if time.monotonic() - start > timeout:
                            raise TimeoutError('T39 time limit')
                        try:
                            writer.writerow([time.time_ns() // 1_000_000, *sample(process)])
                            stream.flush()
                        except OSError:
                            if process.poll() is None:
                                raise
                        time.sleep(.5)
                finally:
                    if process.poll() is None:
                        process.terminate()
        text = log.read_text(encoding='utf-8', errors='replace')
        errors = [s for s in text.splitlines() if 'ERROR:' in s or 'T39 FAIL' in s or 'EXCEPTION' in s.upper()]
        ok = process.returncode == 0 and not errors and 'PETS_READY' in text
        if mode == 'startup':
            state = json.loads((folder / 'world/world.json').read_text(encoding='utf-8-sig'))
            ok = ok and verify_egg(state, previous)
            previous = state
            print('startup', attempt + 1, 'version', state['Version'], 'revision', state['Revision'])
        else:
            ok = ok and 'T39 DONE' in text
            if fresh_profile and not (profile / 'shader_cache').is_dir():
                raise RuntimeError('New Godot shader cache not confirmed')
            ok = finish_route(folder, mode, ok)
        if not ok:
            raise RuntimeError(f'{log}\n' + '\n'.join(errors[:5] + text.splitlines()[-7:]))
    print('OK', mode)
    return folder


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('release', type=Path)
    parser.add_argument('mode', choices=['startup', 'rehearse', 'smoke', 'full'])
    parser.add_argument('--pc-free', action='store_true')
    parser.add_argument('--fresh-profile', action='store_true', help='Smoke with a new Godot user directory')
    options = parser.parse_args()
    if options.mode == 'full' and not options.pc_free:
        parser.error('Confirm the PC is available before using --pc-free')
    if options.fresh_profile and options.mode != 'smoke':
        parser.error('--fresh-profile requires smoke')
    launch(options.release.resolve(), options.mode, fresh_profile=options.fresh_profile)
