#!/usr/bin/env python3
"""Compare AOT NGUI redraw behavior on idle, clamped and changing Settings."""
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

# All three routes use the same menu setup and duration. R at 100% is
# deliberately a no-op; L/R changes the actual slider and focus remains fixed.
PATTERNS = {'idle': '....', 'clamped': 'R.R.', 'changing': 'L.R.', 'focus': 'U.D.'}
FRAMES = re.compile(r'menu-(\d+)\.ppm$')


def measurements(lines):
    match = re.findall(r'NGUI texture totals ([^\r\n]+)', lines)
    if len(match) != 1:
        raise ValueError('use a Linux player built with native profiling')
    counters = {k:int(v) for k,v in re.findall(r'(\w+)=(\d+)', match[0])}
    windows = [{k:int(v) for k,v in re.findall(r'(\w+)=(-?\d+)', line)}
               for line in lines.splitlines() if line.startswith('PROFILE ')]
    # The first window includes entry (and boot); the last can include
    # Back. Treat those separately from complete steady Settings windows.
    steady = windows[1:-1]
    summary = {k: statistics.median(window[k] for window in steady)
               for k in ('draws','ngui_us','avg_us','median_us') if steady and all(k in w for w in steady)}
    return dict(counters=counters, windows=windows, steady_window_medians=summary)


def visible_frames(profile, ticks):
    captures = {}
    for path in profile.glob('menu-*.ppm'):
        match = FRAMES.fullmatch(path.name)
        if match:
            captures[int(match[1])] = hashlib.sha256(path.read_bytes()).digest()
    if not captures or min(captures) > 5 or max(captures) > ticks:
        raise ValueError('missing or out-of-route captures')
    latest = None
    samples = []
    for tick in range(ticks+1):
        latest = captures.get(tick, latest)
        if tick >= 5:
            samples.append(latest)
    return samples, len(captures)


def execute(package, work, route, captures, dirty_only, lossless_la):
    work.mkdir()
    # The focus case moves to the one-row Clouds setting before wrapping.
    prefix = 'DDDCCBDC' if route=='focus' else 'DDDCC'
    trace = prefix + PATTERNS[route]*(10 if captures else 36) + 'BB'
    env = dict(os.environ, LD_LIBRARY_PATH=os.environ.get('LD_LIBRARY_PATH',''),
               LP_NUM_THREADS=os.environ.get('LP_NUM_THREADS','2'), CC_NGUI_TEXTURE_MIB='13',
               MESA_SHADER_CACHE_DIR=str(work.parent/'shader-cache'))
    for key in ('CC_AOT_PLAYER','CC_LINEAR_NGUI_TEXTURE_LOOKUP','CC_DIRECT_UI',
                'CC_DIRECT_NGUI_GEOMETRY','CC_PROFILE_NO_CAPTURES','CC_TRACE_WAIT','CC_NGUI_DIRTY_ONLY'):
        env.pop(key,None)
    if dirty_only is not None:
        env['CC_NGUI_DIRTY_ONLY']='1' if dirty_only else '0'
    if lossless_la is not None:
        env['CC_NGUI_LOSSLESS_LA']='1' if lossless_la else '0'
    if not captures:
        env['CC_PROFILE_NO_CAPTURES']='1'
    cpu_start = resource.getrusage(resource.RUSAGE_CHILDREN)
    started = time.monotonic()
    with (work/'run.log').open('w', encoding='utf-8') as out:
        result = subprocess.run([str(package/'run.sh'),'--aot','--trace',trace],
                                cwd=work,env=env,stdout=out,stderr=subprocess.STDOUT,timeout=140)
    elapsed = time.monotonic()-started
    cpu_end = resource.getrusage(resource.RUSAGE_CHILDREN)
    cpu_seconds = ((cpu_end.ru_utime-cpu_start.ru_utime) +
                   (cpu_end.ru_stime-cpu_start.ru_stime))
    log = (work/'run.log').read_text(encoding='utf-8',errors='replace')
    if result.returncode or 'Screen Settings' not in log or f'Input {len(trace)} B' not in log:
        raise ValueError(f'{work.name}: Settings trace did not complete')
    if route=='focus' and log.count('Screen Settings')!=2:
        raise ValueError(f'{work.name}: focus route did not visit a second settings tab')
    if route=='changing' and not all(s in log for s in ('Original audio Master 90%', 'Original audio Master 100%')):
        raise ValueError(f'{work.name}: slider never changed through the expected values')
    stats = measurements(log)
    stats['seconds'] = round(elapsed,4)
    stats['cpu_seconds'] = round(cpu_seconds,4)
    if not captures:
        return None, stats
    profile, = work.glob('evolved-check.*')
    frames,n = visible_frames(profile,len(trace))
    stats['captured_swaps'] = n
    return frames,stats


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('baseline',type=Path,help='profiled Linux package directory')
    parser.add_argument('candidate',type=Path,help='profiled Linux package directory')
    parser.add_argument('output',type=Path,help='new output directory')
    parser.add_argument('--toggle',action='store_true',help='enable CC_NGUI_DIRTY_ONLY only for candidate; permits the same binary')
    parser.add_argument('--lossless-la',action='store_true',help='also switch to lossless LA only for candidate')
    parser.add_argument('--repeat',type=int,default=5)
    parser.add_argument('--route',action='append',choices=tuple(PATTERNS))
    args = parser.parse_args()
    if not 2 <= args.repeat <= 15:
        parser.error('--repeat must be 2–15')
    packages = {'baseline':args.baseline.resolve(), 'candidate':args.candidate.resolve()}
    manifests = [p/'Evolved/files.sha256' for p in packages.values()]
    if manifests[0].read_bytes() != manifests[1].read_bytes():
        parser.error('the two packages must use the exact same data manifest')
    output = args.output.resolve()
    output.mkdir()
    for route in dict.fromkeys(args.route or PATTERNS):
        results = {k:[] for k in packages}
        cpu_results = {k:[] for k in packages}
        originals = {}
        for repeat in range(args.repeat+1):
            order = tuple(packages) if repeat%2==0 else tuple(reversed(packages))
            for name in order:
                frames,stats = execute(packages[name],output/f'{route}-{repeat}-{name}',route,
                                       repeat==0,(name=='candidate') if args.toggle else None,
                                       (name=='candidate') if args.lossless_la else None)
                print(json.dumps(dict(route=route,run=repeat,policy=name,**stats)),flush=True)
                if repeat==0:
                    originals[name]=frames
                else:
                    results[name].append(stats['seconds'])
                    cpu_results[name].append(stats['cpu_seconds'])
            if repeat==0:
                a,b = originals.values()
                equal = sum(x==y for x,y in zip(a,b))
                print(json.dumps(dict(route=route,visible_ticks=len(a),identical_ticks=equal)),flush=True)
                if not a or equal!=len(a) or len(a)!=len(b):
                    raise SystemExit(f'{route}: visible frame parity failed')
        print(json.dumps(dict(route=route,
                              median_seconds={k:statistics.median(v) for k,v in results.items()},
                              median_cpu_seconds={k:statistics.median(v) for k,v in cpu_results.items()})),flush=True)


if __name__ == '__main__':
    main()
