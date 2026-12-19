"""Run A/B cache policies on an actual Linux ChocolateCake data pack."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import statistics
import subprocess
import time

TRACE = 'DDDCC' + 'LR' * 40 + 'BB'  # enter Options/Audio, change volume, return

def values(text):
    return {k:int(v) for k,v in re.findall(r'([a-z0-9_]+)=(-?\d+)',text)}

def execute(player, backend, root, label, route, captures):
    work = root / label
    work.mkdir()
    env = dict(os.environ, LP_NUM_THREADS=os.environ.get('LP_NUM_THREADS','2'),
               MESA_SHADER_CACHE_DIR=str(root / 'shader-cache'))
    env.pop('CC_LINEAR_NGUI_TEXTURE_LOOKUP',None)
    env.pop('CC_PROFILE_NO_CAPTURES',None)
    baseline = label.endswith('-old')
    env['CC_NGUI_TEXTURE_MIB'] = '8' if baseline else '13'
    if baseline:
        env['CC_LINEAR_NGUI_TEXTURE_LOOKUP']='1'
    if route=='settings' and not captures:
        env['CC_PROFILE_NO_CAPTURES']='1'
    args = ['--trace', TRACE] if route=='settings' else ['--probe']
    started = time.monotonic()
    with (work / 'console.log').open('w',encoding='utf-8') as out:
        ret = subprocess.run([str(player / 'run.sh'), '--'+backend, *args], cwd=work, env=env,
                             stdout=out, stderr=subprocess.STDOUT, timeout=160)
    elapsed = round(time.monotonic()-started,3)
    lines = (work / 'console.log').read_text(encoding='utf-8',errors='replace').splitlines()
    assert ret.returncode==0,(label,ret.returncode,lines[-10:])
    totals=next((values(l) for l in lines if l.startswith('NGUI texture totals ')),None)
    if not totals:
        raise RuntimeError(f'{label}: use a player built with CC_PROFILE enabled')
    if route=='settings':
        assert any('Screen Settings' in l for l in lines),label
    else:
        assert any('Save day 9 / restore day 9' in l for l in lines),label
    windows=[values(l) for l in lines if l.startswith('PROFILE ')]
    frames={}
    path=next(work.glob('evolved-check.*'))
    for data in path.glob('*.ppm'):
        frames[data.name]=hashlib.sha256(data.read_bytes()).hexdigest()
    stats={'backend':backend,'route':route,'trial':label,'seconds':elapsed,'totals':totals,'windows':windows}
    print(json.dumps(stats),flush=True)
    return frames,stats

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('player',type=Path)
    parser.add_argument('output',type=Path)
    parser.add_argument('--backend',choices=['mono','aot'],default='mono')
    parser.add_argument('--repeat',type=int,default=3)
    parser.add_argument('--route',choices=['settings','classic','both'],default='both')
    args=parser.parse_args()
    args.output=args.output.resolve()
    args.output.mkdir()
    if args.repeat<1:
        raise ValueError('repeat must be positive')
    for route in ['settings','classic'] if args.route=='both' else [args.route]:
        elapsed={'old':[],'new':[]}
        for i in range(args.repeat):
            runs={}
            for mode in ('old','new') if i%2==0 else ('new','old'):
                frames,stats=execute(args.player.resolve(),args.backend,args.output,f'{route}-{i}-{mode}',route,i==0)
                runs[mode]=frames
                if i or args.repeat==1:
                    elapsed[mode].append(stats['seconds'])
            if i==0:
                old,new=runs['old'],runs['new']
                common=old.keys()&new.keys()
                different=sorted(k for k in common if old[k]!=new[k])
                print(json.dumps({'route':route,'captures_old':len(old),'captures_new':len(new),'exact':len(common)-len(different),'different':different}),flush=True)
                if route=='settings':
                    assert len(common)==88 and old==new, 'Expected exactly 88 pixel-identical Settings frames'
                else:
                    # Campaign HUD paths contain live game RNG. Compare
                    # repeated old/old or new/new in addition to the A/B.
                    for name in ('title.ppm','single.ppm','plague.ppm','genes.ppm','difficulty.ppm','name.ppm'):
                        assert name in common and old[name]==new[name], f'Classic setup screenshot changed: {name}'
        print(json.dumps({'route':route,'timing_trials':elapsed,
                          'median_seconds':{k:statistics.median(v) for k,v in elapsed.items()}}),flush=True)
if __name__=='__main__':
    main()
