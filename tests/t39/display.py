"""Additional T39 Windows probes. No gameplay unless --pc-free is explicit."""
import argparse
import csv
from dataclasses import dataclass
import json
from pathlib import Path
import tempfile

from run import launch


@dataclass(frozen=True)
class Case:
    fps: int = 60
    width: int = 1280
    height: int = 800
    shadows: int = 2
    blur: bool = True
    sync: bool = False
    mode: int = 1  # ScreenMode.Window
    scaled: bool = False

    def device(self):
        return {'Display': dict(Mode=self.mode, Width=self.width, Height=self.height),
                'Graphics': dict(Fps=self.fps, VSync=self.sync, Shadows=self.shadows, Blur=self.blur)}


CASES = {
    'cap30': Case(30, shadows=0, blur=False),
    'cap120': Case(120, shadows=0, blur=False),
    'wide120': Case(120, 1920, 1080, shadows=1),
    'small': Case(width=800, height=500),
    'scaled': Case(scaled=True),
    'desktop': Case(width=0, height=0, mode=0, sync=True),
    'exclusive': Case(width=0, height=0, mode=2, sync=True),
}


def spikes(intervals):
    return sum(us > 50_000 for us in intervals)


def validate(case, actual):
    if actual.get('fps') != case.fps or actual.get('vsync') != case.sync:
        raise ValueError('Timing settings not applied')
    if actual.get('mode') != {0: 3, 1: 0, 2: 4}[case.mode]:
        raise ValueError('Unexpected window mode or fallback')
    window = actual.get('window')
    if not window or (case.mode == 1 and window != [case.width, case.height]):
        raise ValueError('Unexpected window size')
    if actual.get('render') != ([2560, 1600] if case.scaled else window):
        raise ValueError('Unexpected render size')
    for field in ('cursor_errors_px', 'glove_errors_px'):
        errors = actual.get(field, [])
        if len(errors) != 3 or not all(0 <= error <= .5001 for error in errors):
            raise ValueError('Missing or inaccurate pointer samples: ' + field)
    if (actual.get('blur') != case.blur or actual.get('shadows') != case.shadows
            or not actual.get('map_size') or actual.get('first_draw_ms', 0) <= 0):
        raise ValueError('Missing visual settings evidence')
    expected = ['map5']
    if case.fps != 60:
        expected = ['map3', 'spring', 'map4', 'map0', 'map5'] + expected
    trips = actual.get('trips', [])
    if [t.get('to') for t in trips] != expected or any(t.get('ms', 0) <= 0 for t in trips):
        raise ValueError('Incomplete map route')
    if case.fps != 60:
        for key in ('lift_ms', 'peak_m', 'bounce_ms', 'bounce_ticks', 'physics_hz', 'fill_ms', 'night_ms',
                    'apple_timer_ms', 'apple_ms', 'pear_timer_ms', 'pear_ms'):
            if not actual.get(key, 0) > 0:
                raise ValueError('Missing timing: ' + key)
        if actual.get('days') != 1:
            raise ValueError('Missing morning save')
        portions = actual.get('portions_ms', [])
        if (len(portions) != 4 or portions[-1] != actual['fill_ms']
                or not all(x < y for x, y in zip([0] + portions, portions))):
            raise ValueError('Missing or unordered water portions')


def collect(folder, case):
    actual = json.loads((folder / 'display.json').read_text(encoding='utf-8'))
    validate(case, actual)
    summary = json.loads((folder / 'summary.json').read_text())
    if not summary['completed'] or summary['mode'] != 'display':
        raise ValueError('Incomplete run')
    with (folder / 'frames.csv').open() as stream:
        actual['over_50ms'] = spikes(int(row['us']) for row in csv.DictReader(stream))
    actual['timings'] = summary['timings']
    actual['peaks_bytes'] = summary['peaks_bytes']
    actual['video_bytes'] = max(int(row['video_bytes']) for row in summary['checkpoints'])
    actual['pck'] = (folder / 'pck.sha256').read_text()
    actual['requested'] = case.device()
    return actual


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('release', type=Path)
    parser.add_argument('case', choices=['all', *CASES])
    parser.add_argument('--pc-free', action='store_true')
    options = parser.parse_args(argv)
    if not options.pc_free:
        parser.error('Confirm the PC is available before using --pc-free')
    output = Path(tempfile.mkdtemp(prefix='Pets-T39-display-')) / 'results.json'
    print(output, flush=True)
    records = {}
    for name in CASES if options.case == 'all' else [options.case]:
        case = CASES[name]
        print(name, case, flush=True)
        folder = launch(options.release.resolve(), 'display', case)
        record = collect(folder, case)
        if records and record['pck'] != next(iter(records.values()))['pck']:
            raise ValueError('Release changed during a series')
        records[name] = dict(record, folder=str(folder))
        output.write_text(json.dumps(records, indent=2))
        print(name, record['timings']['total'], 'over 50ms', record['over_50ms'], flush=True)


if __name__ == '__main__':
    main()
