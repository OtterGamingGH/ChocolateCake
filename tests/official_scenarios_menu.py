#!/usr/bin/env python3
"""Replay the matching original Official Scenarios screen through the Linux launcher."""
import argparse
import os
from pathlib import Path
import re
import subprocess


def replay(launcher, backend, dest, taps, trace):
    dest.mkdir()
    env = dict(os.environ, LP_NUM_THREADS='1', CC_TITLE_PROMO_SEED='1', CC_TRACE_TAPS=taps)
    env.pop('CC_PROFILE_NO_CAPTURES', None)
    with (dest/'replay.log').open('w') as log:
        subprocess.run([launcher, '--'+backend, '--trace', trace], cwd=dest, env=env,
                       stdout=log, stderr=subprocess.STDOUT, check=True, timeout=100)
    output = (dest/'replay.log').read_text(errors='replace')
    if 'NGUI official row pool=6' not in output or not re.search(r'Trace captures=\d+ result=0', output):
        raise ValueError(f'Original pane did not run: {dest}')
    return output


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('launcher', type=Path)
    parser.add_argument('out', type=Path)
    parser.add_argument('--backend', choices=('mono','aot'), default='mono')
    args = parser.parse_args()
    args.out.mkdir()
    launcher = str(args.launcher.resolve(strict=True))
    for name, taps, trace, markers in (
        ('edges','542,374 285,172 542,374 285,398 701,425','CDDDDC...@..@..@..@..@..B....',(
            'smallpox focus=30 first=27','xenophobia focus=35 first=30','to=Scenarios focus=35 mode=Official')),
        ('selection','282,224 701,425','CDDDDC...@..@..B....',(
            'antivax focus=1 first=0 portrait_loads=6','Screen Plague','to=Scenarios focus=1 mode=Official')),
        ('back','542,355 243,425','CDDDDC...@..@....',(
            'sovereign_default focus=31 first=28','from=Scenarios row=31 to=Single focus=4 mode=Official')),
    ):
        log=replay(launcher,args.backend,args.out/name,taps,trace)
        if any(m not in log for m in markers):
            raise ValueError(f'Original scenario interaction not verified: {name}')
        if name=='edges':
            final=re.findall(r'xenophobia focus=35 first=30 portrait_loads=(\d+)',log)
            if final!=['18','18']:
                raise ValueError('Re-entering the same scenario range reloaded its portraits')
    print(f'Passed {args.backend}: original scenario rows, top/bottom touch, Play, Back, retained portraits')


if __name__=='__main__':
    main()
