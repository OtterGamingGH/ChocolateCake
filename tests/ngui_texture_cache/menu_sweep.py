#!/usr/bin/env python3
"""Compare optional NGUI cache budgets across actual Linux AOT menu routes."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import resource
import statistics
import subprocess
import time

# Use actual input routes, not a synthetic GL workload. The experimental
# dirty-only switch is disabled in both builds, and 3D previews are unchanged.
ROUTES = {
    'settings-tabs': ('DDDCCB' + 'DCB' * 4 + 'B', 'Screen Settings'),
    'settings-audio': ('DDDCC' + 'LR' * 30 + 'BB', 'Original audio Master 90%'),
    'settings-clouds': ('DDDCCBDC' + 'LR' * 25 + 'BB', 'Screen Settings'),
    'title-options-help': ('DCBDCDDCBBDCCBBDCBDCB', 'Screen Help'),
    'help-guide': ('DDDDCDC' + 'D' * 8 + 'BDCB', 'Screen Guide'),
    'classic-picker': ('CC' + 'D' * 12 + 'UCB', 'Picker Plague'),
    'special-picker': ('CX' + 'D' * 5 + 'UCB', 'Picker Special'),
    'cure-picker': ('CDDC' + 'D' * 8 + 'UCB', 'Picker Cure'),
    'speed-picker': ('CDDDC' + 'D' * 12 + 'UCB', 'Picker Speed'),
    'official-scenarios': ('CDDDDC' + 'D' * 12 + 'YB', 'Screen Scenarios'),
}


def run(package, output, label, budget, trial):
    trace, marker = ROUTES[label]
    work = output/f'{label}-{budget}-{trial}'
    work.mkdir()
    capture = trial == 0
    env = dict(os.environ, LP_NUM_THREADS='2', CC_NGUI_TEXTURE_MIB=str(budget),
               MESA_SHADER_CACHE_DIR=str(output/'shader-cache'))
    for key in ('CC_NGUI_DIRTY_ONLY', 'CC_AOT_PLAYER', 'CC_DIRECT_UI',
                'CC_DIRECT_NGUI_GEOMETRY', 'CC_LINEAR_NGUI_TEXTURE_LOOKUP',
                'CC_PROFILE_NO_CAPTURES', 'CC_TRACE_WAIT', 'CC_TRACE_WINS'):
        env.pop(key, None)
    if not capture:
        env['CC_PROFILE_NO_CAPTURES'] = '1'
    cpu_start = resource.getrusage(resource.RUSAGE_CHILDREN)
    start = time.monotonic()
    logfile = work/'run.log'
    with logfile.open('w', encoding='utf-8') as log:
        proc = subprocess.run([str(package/'run.sh'), '--aot', '--trace', trace],
                              stdout=log, stderr=subprocess.STDOUT, cwd=work, env=env, timeout=160)
    elapsed = time.monotonic() - start
    cpu_end = resource.getrusage(resource.RUSAGE_CHILDREN)
    log = logfile.read_text(encoding='utf-8', errors='replace')
    if proc.returncode or marker not in log or f'Input {len(trace)} {trace[-1]}' not in log:
        raise RuntimeError(f'{work.name}: route did not complete as expected')
    if label == 'settings-clouds' and log.count('Screen Settings') != 2:
        raise RuntimeError(f'{work.name}: the trace missed the second Settings screen')
    counter_line = re.search(r'^NGUI texture totals (.*)$', log, re.M)
    if not counter_line:
        raise RuntimeError('use a Linux player built with native profiling')
    counters = {k:int(v) for k,v in re.findall(r'(\w+)=(\d+)', counter_line[1])}
    frames = {}
    if capture:
        profile, = work.glob('evolved-check.*')
        frames = {f.name: hashlib.sha256(f.read_bytes()).digest() for f in profile.glob('menu-*.ppm')}
        if not frames:
            raise RuntimeError(f'{work.name}: missing framebuffer captures')
    measurement = dict(route=label, budget_mib=budget, trial=trial, counters=counters,
                       frames=len(frames), seconds=round(elapsed,4),
                       cpu_seconds=round(cpu_end.ru_utime+cpu_end.ru_stime-
                                         cpu_start.ru_utime-cpu_start.ru_stime,4))
    print(json.dumps(measurement), flush=True)
    return frames,measurement


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('package', type=Path)
    parser.add_argument('output', type=Path, help='new report directory')
    parser.add_argument('--budgets', type=int, nargs=2, default=(13,16), metavar=('BASE', 'TEST'))
    parser.add_argument('--repeat', type=int, default=2, help='warm timing pairs after capture pair')
    parser.add_argument('--route', action='append', choices=tuple(ROUTES))
    args = parser.parse_args()
    base,test = args.budgets
    if base==test or not all(8 <= n <= 16 for n in args.budgets) or not 1 <= args.repeat <= 15:
        parser.error('choose two different budgets from 8–16 MiB and 1–15 timing pairs')
    package = args.package.resolve()
    output = args.output.resolve()
    output.mkdir()
    for route in dict.fromkeys(args.route or ROUTES):
        timings = {base:[],test:[]}
        for trial in range(args.repeat+1):
            order = (base,test) if trial%2==0 else (test,base)
            obs = {n:run(package,output,route,n,trial) for n in order}
            if trial:
                for n,(_,r) in obs.items():
                    timings[n].append(r['cpu_seconds'])
                continue
            left,right = [obs[b][0] for b in (base,test)]
            exact = sum(left[k] == right[k] for k in left.keys() & right.keys())
            print(json.dumps(dict(route=route, exact_frames=exact,
                                  total_frames=max(len(left),len(right)), identical=left==right)),flush=True)
            if left!=right:
                raise SystemExit(f'{route}: the visible output changed')
        print(json.dumps(dict(route=route, median_cpu_seconds={
            n:statistics.median(s) for n,s in timings.items()})),flush=True)


if __name__ == '__main__':
    main()
