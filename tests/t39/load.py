"""Run T37's garden and controlled flight separately from the continuous route."""
import argparse
import csv
import json
from pathlib import Path
import subprocess
import sys
import time

from metrics import frames, nearest_sample
from run import sample

TESTS = Path(__file__).resolve().parents[1]
sys.path.extend([str(TESTS), str(TESTS / 'stage49')])
from stage49 import run as harness
from cases import Case


def report(root):
    with (root / 'memory.csv').open() as stream:
        samples = list(csv.DictReader(stream))
    with (root / 'load.csv').open() as stream:
        intervals = list(csv.DictReader(stream))
    markers = [json.loads(line[5:]) for line in (root / 'test1.log').read_text(encoding='utf-8-sig').splitlines()
               if line.startswith('LOAD ')]
    expected = ['orbit','flight','end'] if 'orbitload03' in root.name else ['start','full','open','replay','map','end'] * 4
    if [m['event'] for m in markers] != expected:
        raise ValueError('Incomplete series')
    for marker in markers:
        closest, delta = nearest_sample(samples, marker)
        marker.update(working=int(closest['working']), private=int(closest['private']), offset_ms=delta)
    rows = []
    for end in (m for m in markers if m['event'] == 'end'):
        lap = end['lap']
        events = [m for m in markers if m['lap'] == lap]
        memory = [r for r in samples if events[0]['epoch_ms'] <= int(r['epoch_ms']) <= end['epoch_ms']]
        frame_times = [int(r['us']) for r in intervals if int(r['lap']) == lap]
        row = dict(lap=lap, timings=frames(frame_times),
                   peak_working=max(int(r['working']) for r in memory),
                   peak_private=max(int(r['private']) for r in memory),
                   events=events)
        rows.append(row)
        print(lap, row['timings'], 'nodes', end['nodes'], 'residual private', end['private'], flush=True)
    (root / 'load.json').write_text(json.dumps(rows, indent=2))


def measure(runner, name):
    case = Case(name, 'GroveLoad', 1, name, True)
    root = harness.new_world(name)
    print(name, root, flush=True)
    harness.prepare(root, name, runner.seed, None)
    harness.configure(runner.stage, case)
    game = runner.stage / 'copy'
    cfg = game / 'override.cfg'
    cfg.write_text(cfg.read_text(encoding='utf-8').replace('[display]', '[display]\nwindow/stretch/mode="viewport"'),
                   encoding='utf-8')
    device = dict(Display=dict(Mode=1, Width=1280, Height=800),
                  Graphics=dict(Fps=60, VSync=False, Shadows=2, Blur=True))
    (root / 'device.cfg').write_text(json.dumps(device))
    log = root / 'test1.log'
    command = [game / 'Pets.exe', '--windowed', '--resolution', '1280x800', '--max-fps', '60',
               '--log-file', log, '--', '--pets-test-root=' + str(root)]
    with (root / 'memory.csv').open('w', newline='') as stream, subprocess.Popen(command, cwd=game) as process:
        writer = csv.writer(stream)
        writer.writerow(['epoch_ms', 'working', 'private', 'peak'])
        deadline = time.monotonic() + 360
        try:
            while process.poll() is None:
                if time.monotonic() > deadline:
                    raise TimeoutError(name)
                try:
                    writer.writerow([time.time_ns() // 1_000_000, *sample(process)])
                except OSError:
                    if process.poll() is None:
                        raise
                time.sleep(.1)
        finally:
            if process.poll() is None:
                process.terminate()
    output = log.read_text(encoding='utf-8-sig')
    if not harness.passed(process.returncode, output) or 'Forward+' not in output or 'Vulkan' not in output:
        raise RuntimeError(f'Check {log}')
    report(root)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('release', type=Path)
    parser.add_argument('name', choices=['load03','orbitload03','all'])
    parser.add_argument('--pc-free', action='store_true', required=True)
    parser.set_defaults(godot=None, rehearsal=None)
    options = parser.parse_args()
    runner = harness.Runner(options)
    for name in (['orbitload03','load03'] if options.name == 'all' else [options.name]):
        measure(runner, name)
