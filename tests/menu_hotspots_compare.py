#!/usr/bin/env python3
"""Compare matching Linux AOT packages using the actual menu input driver."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess

FRONT = {
    'title': ('DU'*12, 'Title presented. Waiting for input.'),
    'single-player': ('C'+'DU'*12, 'Screen Single'),
    'round-trips': ('CB'*12, 'Screen Single'),
    'help-guide': ('DDDDCDC'+'D'*10+'BBDU', 'Screen Guide'),
    'classic': ('CC'+'DU'*12+'BB', 'Picker Plague'),
    'cure': ('CDDC'+'DU'*12+'BB', 'Picker Cure'),
    'official-scenarios': ('CDDDDC'+'DDDUUU'*4+'B', 'Screen Scenarios'),
}


PICKER = {
    'classic': ('CC'+'DU'*15+'BB', 'Picker Plague'),
    'cure': ('CDDC'+'DU'*15+'BB', 'Picker Cure'),
    'classic-eviction': ('CC'+'DDUU'*8+'BB', 'Picker Plague'),
    'special-eviction': ('CX'+'DDUU'*8+'BB', 'Picker Special'),
    'guide': ('DDDDCDC'+'D'*10+'BBDU', 'Screen Guide'),
}


def compare(packages, output, cases, picker=False):
    output.mkdir()
    for name, (trace, marker) in cases.items():
        by_mode = {}
        loads = {}
        for mode, package in packages.items():
            work = output/f'{name}-{mode}'
            work.mkdir()
            env = dict(os.environ, LP_NUM_THREADS='2', CC_NGUI_TEXTURE_MIB='13',
                       CC_NGUI_LOSSLESS_LA='1')
            for key in ('CC_AOT_PLAYER', 'CC_TRACE_WAIT', 'CC_PROFILE_NO_CAPTURES',
                        'CC_DIRECT_UI', 'CC_DIRECT_NGUI_GEOMETRY'):
                env.pop(key, None)
            logfile = work/'run.log'
            with logfile.open('w') as log:
                subprocess.run([package/'run.sh', '--aot', '--trace', trace],
                               cwd=work, env=env, stdout=log,
                               stderr=subprocess.STDOUT, check=True, timeout=160)
            log = logfile.read_text(errors='replace')
            if marker not in log or f'Input {len(trace)} {trace[-1]}' not in log:
                raise RuntimeError(f'{name}: did not complete intended route')
            pixels = {f.name: hashlib.sha256(f.read_bytes()).digest()
                      for f in work.glob('evolved-check.*/menu-*.ppm')}
            by_mode[mode] = pixels
            loads[mode] = sum(x.startswith("Preview model=") for x in log.splitlines())
        base, test = by_mode['baseline'], by_mode['candidate']
        if not base or base != test:
            raise RuntimeError(f'{name}: visible capture sequence or pixels changed')
        if picker and name in ('classic', 'cure'):
            if loads['baseline'] < 20 or loads['candidate'] != 2:
                raise RuntimeError(f'{name}: failed to exercise repeat loads and two-entry reuse: {loads}')
        print(json.dumps({'route': name, 'exact_frames': len(base), 'asset_loads': loads}), flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('baseline', type=Path)
    parser.add_argument('candidate', type=Path)
    parser.add_argument('output', type=Path)
    parser.add_argument('--picker', action='store_true', help='compare the ordered background fix against the additional picker fix')
    args = parser.parse_args()
    packages = {'baseline': args.baseline.resolve(), 'candidate': args.candidate.resolve()}
    manifests = [(p/'Evolved/files.sha256').read_bytes() for p in packages.values()]
    if manifests[0] != manifests[1]:
        parser.error('both packages must have the same data manifest')
    compare(packages, args.output.resolve(), PICKER if args.picker else FRONT, args.picker)


if __name__ == '__main__':
    main()
