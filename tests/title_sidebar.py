#!/usr/bin/env python3
"""Replay the shipped title sidebar through the Linux launcher and real touch path."""
import argparse
import os
from pathlib import Path
import re
import subprocess


def run(launcher, backend, dest, trace, taps='', seed='1'):
    dest.mkdir()
    env = dict(os.environ, LP_NUM_THREADS='1', CC_TITLE_PROMO_SEED=seed, CC_TRACE_TAPS=taps)
    for k in ('CC_PROFILE_NO_CAPTURES', 'CC_TRACE_WAIT', 'CC_TRACE_WINS'):
        env.pop(k, None)
    with (dest/'replay.log').open('w') as log:
        subprocess.run([launcher, '--'+backend, '--trace', trace], cwd=dest, env=env,
                       stdout=log, stderr=subprocess.STDOUT, check=True, timeout=100)
    output = (dest/'replay.log').read_text(errors='replace')
    if 'NGUI original Title sidebar ready' not in output or not re.search(r'Trace captures=\d+ result=0', output):
        raise ValueError(f'Original sidebar did not run: {dest}')
    return output


def crop_tiles(dest):
    tiles = []
    for path in sorted(dest.glob('evolved-check.*/menu-*.ppm')):
        raw = path.read_bytes()
        header = b'P6\n960 544\n255\n'
        if not raw.startswith(header):
            raise ValueError(f'Invalid framebuffer: {path}')
        image = memoryview(raw)[len(header):]
        if len(image) != 960*544*3:
            raise ValueError(f'Truncated framebuffer: {path}')
        tiles.append(b''.join(image[(y*960+806)*3:(y*960+900)*3] for y in range(168, 300)))
    return tiles


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('launcher', type=Path)
    parser.add_argument('out', type=Path)
    parser.add_argument('--backend', choices=('mono','aot'), default='mono')
    args = parser.parse_args()
    launcher = str(args.launcher.resolve(strict=True))
    args.out.mkdir()
    dest = args.out/'rotation'
    log = run(launcher, args.backend, dest, '@.@.@.@.@.@.@.C.B.@....',
              '910,332 910,332 910,332 811,332 835,332 860,332 883,330 853,200')
    steps = re.findall(r'NGUI title promo (\w+) card=(\d+)', log)
    expected = [('enable','0'),('next','1'),('next','2'),('next','0'),('previous','2'),
                ('dot','0'),('dot','1'),('dot','2'),('enable','0')]
    if steps != expected or 'NGUI title action Card not opened (offline)' not in log:
        raise ValueError(f'Rotation, re-entry or offline card failed: {steps}')
    tiles = crop_tiles(dest)
    if len(tiles)<8 or len(set(tiles[:3]))!=3 or tiles[0]!=tiles[3] or tiles[2]!=tiles[4]:
        raise ValueError('Controls did not produce the expected distinct and repeatable title-card pixels')
    for name, tap, marker in (
        ('cure','868,512','to=Cure focus=0 mode=Cure'),
        ('outbreak','867,462','to=Outbreak focus=0 mode=Outbreak'),
        ('xenolith','862,413','to=Special focus=4 mode=Classic'),
        ('soundtrack','935,29','to=Settings focus=0'),
        ('discord','836,28','title action Discord not opened (offline)'),
        ('mobile','885,30','title action Mobile not opened (offline)'),
        ('feedback','857,367','title action Feedback not opened (offline)'),
    ):
        if marker not in run(launcher, args.backend, args.out/name, '@....B....', tap):
            raise ValueError(f'Original title route not reached: {name}')
    idle = run(launcher,args.backend,args.out/'idle','.'*120)
    if 'Trace captures=1 result=0' not in idle:
        raise ValueError('Title presented again during idle')
    prof = [s for s in idle.splitlines() if s.startswith('PROFILE ')]
    if prof and (len(prof)<3 or any('draws=0 uploads=0' not in s for s in prof[-2:])):
        raise ValueError('Repeated original title rendering during idle')
    print(f'Passed {args.backend}: original cards, touch buttons, local routes, title re-entry and idle')


if __name__ == '__main__':
    main()
