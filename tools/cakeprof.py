#!/usr/bin/env python3
"""Export the fixed windows from ChocolateCake's optional PROFILE log."""
import argparse
import csv
import json
import re
import statistics
from collections import defaultdict
from pathlib import Path

NATIVE = re.compile(r'^\[\s*(\d+) ms f=(\d+) tid=[0-9a-fA-F]+\] \S+ \S+ (.*)$')
PROFILE = 'PROFILE '
SCENES = ('Screen ', 'Overlay ', 'Disease tab ', 'Report ', 'Picker ')
REQUIRED = ('frames', 'avg_us', 'median_us', 'p95_us', 'worst_us', 'over_33ms')
PRESENT = ('window_us', 'present_count', 'present_samples', 'present_dropped', 'present_p95_us')
LABEL = re.compile(r'[A-Za-z0-9][A-Za-z0-9_.-]{0,62}\Z')


def read_windows(lines):
    scene = 'Startup'
    scenes = {scene}
    for line in lines:
        line = line.rstrip('\r\n')
        native = NATIVE.fullmatch(line)
        if native is None:
            timestamp = frame = None
        else:
            timestamp, frame, line = native.groups()
            timestamp, frame = int(timestamp), int(frame)
        if line.startswith(SCENES):
            if line.startswith('Picker '):
                line = ' '.join(line.split(maxsplit=2)[:2])
            if line in ('Overlay Map', 'Screen Map'):
                line = 'Screen Map'
            scene = line
            scenes.add(scene)
        if not line.startswith(PROFILE):
            continue
        parsed = {}
        for word in line[len(PROFILE):].split():
            key, sep, value = word.partition('=')
            if not sep or not re.fullmatch(r'[a-z][a-z0-9_]*', key) or key in parsed:
                raise ValueError(f'Invalid PROFILE field: {word!r}')
            if not re.fullmatch(r'-?[0-9]{1,20}', value):
                raise ValueError(f'Invalid PROFILE value for {key}: {value!r}')
            if key in {'run', 'window', 'timestamp_ms', 'frame', 'scene', 'end_scene'}:
                raise ValueError(f'Reserved PROFILE field: {key}')
            parsed[key] = int(value)
        if any(key not in parsed or parsed[key] < 0 for key in REQUIRED):
            raise ValueError('PROFILE is missing required nonnegative statistics')
        if not 0 < parsed['frames'] <= 60 or parsed['over_33ms'] > parsed['frames']:
            raise ValueError('Invalid PROFILE window sample count')
        if not parsed['median_us'] <= parsed['p95_us'] <= parsed['worst_us']:
            raise ValueError('Invalid PROFILE percentile ordering')
        if set(PRESENT).intersection(parsed):
            if any(k not in parsed or parsed[k] < 0 for k in PRESENT):
                raise ValueError('PROFILE has an incomplete presentation window')
            if not parsed['window_us'] or parsed['present_samples'] > 128:
                raise ValueError('Invalid presentation window sample count')
            intervals = parsed['present_samples'] + parsed['present_dropped']
            if intervals not in {parsed['present_count'], max(0, parsed['present_count']-1)}:
                raise ValueError('Invalid presentation interval count')
            if not parsed['present_samples'] and parsed['present_p95_us']:
                raise ValueError('Presentation p95 without a sample')
        yield dict(timestamp_ms=timestamp, frame=frame,
                   scene=scene if len(scenes) == 1 else 'Mixed',
                   end_scene=scene, **parsed)
        scenes = {scene}


def summarize(rows):
    groups = defaultdict(list)
    for row in rows:
        groups[(row['run'], row['scene'])].append(row)
    result = []
    for (run, scene), samples in sorted(groups.items()):
        n = sum(row['frames'] for row in samples)
        row = dict(run=run, scene=scene, windows=len(samples), frames=n,
                           mean_frame_us=round(sum(row['avg_us'] * row['frames'] for row in samples)/n, 2),
                           median_window_median_us=statistics.median(row['median_us'] for row in samples),
                           median_window_p95_us=statistics.median(row['p95_us'] for row in samples),
                           worst_frame_us=max(row['worst_us'] for row in samples),
                           frames_over_33ms=sum(row['over_33ms'] for row in samples))
        present = [v for v in samples if 'present_count' in v]
        if present:
            elapsed = sum(v['window_us'] for v in present)
            count = sum(v['present_count'] for v in present)
            p95s = [v['present_p95_us'] for v in present if v['present_samples'] and not v['present_dropped']]
            row.update(present_windows=len(present), present_count=count,
                       mean_app_presents_per_second=round(1e6*count/elapsed, 2),
                       median_window_present_p95_us=statistics.median(p95s) if p95s else None,
                       present_intervals_dropped=sum(v['present_dropped'] for v in present))
        result.append(row)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--run', nargs=2, action='append', required=True, metavar=('LABEL', 'RUNTIME_LOG'))
    parser.add_argument('--out', type=Path, required=True, help='new report directory')
    args = parser.parse_args()
    rows = []
    used = set()
    for label, src in args.run:
        if not LABEL.fullmatch(label) or label in used:
            parser.error('run labels must be unique, simple names starting with a letter or digit')
        used.add(label)
        try:
            with Path(src).open(encoding='utf-8', errors='replace') as log:
                run = [dict(run=label, window=i, **row)
                       for i, row in enumerate(read_windows(log), 1)]
        except (OSError, ValueError) as error:
            parser.error(f'{label}: {error}')
        if not run:
            parser.error(f'{label}: no full PROFILE windows; use a profiling build and capture at least 60 input polls')
        rows.extend(run)
    args.out.mkdir()
    prefix = ['run', 'window', 'timestamp_ms', 'frame', 'scene', 'end_scene']
    fields = prefix + sorted({key for row in rows for key in row}.difference(prefix))
    with (args.out/'windows.csv').open('w', newline='', encoding='utf-8') as output:
        csvout = csv.DictWriter(output, fieldnames=fields)
        csvout.writeheader()
        csvout.writerows(rows)
    report = dict(note='Frame statistics summarize 60 input polls, not displayed frames. App presents count completed swap calls, not scanout. Window percentiles are not global percentiles.',
                  results=summarize(rows))
    (args.out/'summary.json').write_text(json.dumps(report, indent=2)+'\n', encoding='utf-8')


if __name__ == '__main__':
    main()
