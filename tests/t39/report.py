"""Rebuild anonymized Markdown tables from an existing full T39 run. No game launch."""
import argparse
from collections import defaultdict
import csv
import json
from pathlib import Path
import re
from statistics import median

from display import CASES, validate
from metrics import frames, verdict, interval_group


def validate_run(data, log):
    if not (data['eligible'] and 'T39 DONE full' in log and verdict(
            data['mode'], data['active'], data['mornings'], data['laps'], data['completed'])):
        raise ValueError('Expected a complete, eligible full run')


def validate_series(records, pck):
    if records.keys() != CASES.keys():
        raise ValueError('Expected every display mode exactly once')
    for name, case in CASES.items():
        record = records[name]
        if record['pck'] != pck:
            raise ValueError('Display PCK differs from full run')
        validate(case, record)


def group_frames(path, summary):
    groups = defaultdict(list)
    days = defaultdict(set)
    last = None
    with path.open(encoding='utf-8-sig', newline='') as stream:
        for row in csv.DictReader(stream):
            last = row
            us = int(row['us'])
            if us <= 0:
                continue
            section = row['section']
            groups['Весь маршрут'].append(us)
            groups['Постановки и сон' if interval_group(row['phase']) == 'presentation' else 'Обычная игра'].append(us)
            if section == 'first':
                groups['Первый проход'].append(us)
            elif section.startswith('lap'):
                day = int(row['days']) + 1
                days[day].add(int(section[3:]))
                groups['Все круги'].append(us)
                groups[f'День {day}'].append(us)
            elif section == 'between':
                groups['Между кругами'].append(us)
            elif section.startswith('night'):
                groups['Вечера и сон'].append(us)
            if row['writing'] == '1':
                groups['Запись'].append(us)
                if row['phase'] in ('forward', 'back', 'reverse', 'house', 'fast', 'map5'):
                    groups['Переходы с записью'].append(us)
            else:
                groups['Без записи'].append(us)
    if (not last or not groups or frames(groups['Весь маршрут']) != summary['timings']['total']
            or float(last['active']) != summary['active'] or int(last['days']) != summary['mornings']
            or int(last['laps']) != summary['laps']
            or sorted(i for laps in days.values() for i in laps) != list(range(1, summary['laps']+1))
            or set(days) != set(range(1, summary['mornings']+1))):
        raise ValueError('Frame data and summary disagree')
    return groups, days


def number(value, digits=3):
    return f'{value:.{digits}f}'.replace('.', ',')


def line(*cells):
    return '| ' + ' | '.join(map(str, cells)) + ' |'


def memory(rows, aggregate=median):
    return [number(aggregate(int(r[key]) for r in rows)/1048576, 1)
            for key in ('working', 'private', 'video_bytes')]


def compare_albums(old, new):
    # Identical sequence on both routes, starting with the second warm lap.
    sessions = []
    for folder in (old, new):
        data = json.loads((folder / 'summary.json').read_text())
        log = (folder / 'engine0.log').read_text(encoding='utf-8')
        validate_run(data, log)
        settings = json.loads((folder / 'device.cfg').read_text())
        signature = [s for s in log.splitlines() if s.startswith(('Godot Engine', 'Vulkan ', 'T39 display '))]
        if len(signature) != 3 or data['laps'] < 11:
            raise ValueError('Missing display or lap evidence')
        sessions.append((settings, signature))
    if sessions[0] != sessions[1]:
        raise ValueError('Different game settings or renderer')
    for folder in (old, new):
        laps = {f'lap{i}': [] for i in range(2, 12)}
        with (folder / 'frames.csv').open() as stream:
            for row in csv.DictReader(stream):
                if row['section'] in laps and row['phase'] == 'album':
                    laps[row['section']].append(int(row['us']))
        if not all(laps.values()):
            raise ValueError('Missing album interval')
        yield frames([us for group in laps.values() for us in group])


def tables(folder, display):
    data = json.loads((folder / 'summary.json').read_text(encoding='utf-8'))
    validate_run(data, (folder / 'engine0.log').read_text(encoding='utf-8'))
    pck = (folder / 'pck.sha256').read_text().strip()
    if not re.fullmatch('[a-f0-9]{64}', pck):
        raise ValueError('Invalid PCK hash')
    groups, days = group_frames(folder / 'frames.csv', data)
    checkpoints = data['checkpoints']
    events = {r['event']: r for r in checkpoints if r['event'] != 'sample'}
    offset = max(abs(int(r['offset_ms'])) for r in checkpoints)
    duration = sum(groups['Весь маршрут']) / 1e6
    yield '## T39 · ' + pck
    yield ''
    yield (f"Маршрут {number(duration)} с, активная игра {number(data['active'])} с. "
           f"Кругов {data['laps']}, утренних пробуждений {data['mornings']}. "
           f"Максимальное смещение замера памяти {offset} мс.")
    yield ''
    yield line('Участок', 'Интервалы', 'Средний FPS', 'Медиана, мс', 'p99, мс', 'Максимум, мс', '> 33,33 мс')
    yield line(*(['---']*7))
    for label in ('Весь маршрут', 'Обычная игра', 'Постановки и сон', 'Первый проход', 'Все круги', *(f'День {d}' for d in sorted(days)),
                  'Между кругами', 'Вечера и сон', 'Запись', 'Без записи', 'Переходы с записью'):
        if not groups[label]:
            yield line(label, 0, '—', '—', '—', '—', '—')
            continue
        t = frames(groups[label])
        yield line(label, t['count'], number(t['fps'], 4), number(t['median_ms']),
                   number(t['p99_ms']), number(t['max_ms']), t['slow'])
    yield ''
    yield line('Точка', 'Рабочий набор, МиБ', 'Приватная, МиБ', 'Видео, МиБ')
    yield line(*(['---']*4))
    yield line('Первый замер', *memory(checkpoints[:1]))
    yield line('Перед кругами', *memory([events['baseline']]))
    for day, indices in sorted(days.items()):
        laps = [events[f'lap{i}'] for i in sorted(indices)]
        yield line(f'Медиана кругов {min(indices)}–{max(indices)}', *memory(laps))
        yield line(f'После сна {day}', *memory([events[f'morning{day}']]))
    peaks = data['peaks_bytes']
    yield line('Пики', number(peaks['peak']/1048576, 1), number(peaks['private']/1048576, 1),
               memory(checkpoints, max)[2])
    yield ''
    yield line('Круг', 'Рабочий набор, МиБ', 'Приватная, МиБ', 'Видео, МиБ', 'Узлы')
    yield line(*(['---']*5))
    for i in range(1, data['laps']+1):
        row = events[f'lap{i}']
        yield line(i, *memory([row]), row['nodes'])
    if display:
        records = json.loads(display.read_text(encoding='utf-8'))
        validate_series(records, pck)
        yield ''
        yield line('Режим', 'Первый вывод, с', 'Средний FPS', 'p99, мс', 'Максимум, мс', '> 50 мс')
        yield line(*(['---']*6))
        for name in CASES:
            record = records[name]
            t = record['timings']['total']
            yield line(name, number(record['first_draw_ms']/1000), number(t['fps'], 4),
                       number(t['p99_ms']), number(t['max_ms']), record['over_50ms'])


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder', type=Path)
    parser.add_argument('--display', type=Path, help='results.json for all seven modes')
    parser.add_argument('--compare', type=Path, help='Full 0.2 measurement with matching display settings')
    options = parser.parse_args()
    try:
        print('\n'.join(tables(options.folder, options.display)))
        if options.compare:
            for stats in compare_albums(options.compare, options.folder):
                print('album 2..11', stats)
    except (OSError, KeyError, ValueError, TypeError) as error:
        parser.exit(1, f'Invalid T39 data: {error}\n')
