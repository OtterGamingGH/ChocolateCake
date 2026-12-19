"""Run the Linux player twice. Compare deterministic frames with and without panel reuse."""
from pathlib import Path
import os, subprocess, sys, tempfile
from PIL import Image, ImageChops

run = Path(sys.argv[1]).resolve() / 'run.sh'
keys = 'CC.....D.......UC...X...C...C...E.......C...'
def capture(parent, direct):
    env = dict(os.environ, CC_MATRIX_TEST='1')
    env.pop('CC_DIRECT_UI', None)
    if direct:
        env['CC_DIRECT_UI'] = '1'
    p = subprocess.run([run, '--trace', keys], cwd=parent, env=env, text=True,
                       stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=180)
    if p.returncode or f'Trace captures={len(keys)} result=0' not in p.stdout:
        raise RuntimeError(p.stdout[-1800:])
    cached = 'NGUI retained layers built=' in p.stdout
    if cached == direct:
        raise RuntimeError('Expected opposite layer paths')
    return Path(next(x[16:] for x in p.stdout.splitlines() if x.startswith('Probe output in ')))

with tempfile.TemporaryDirectory() as work:
    cache, direct = capture(work, False), capture(work, True)
    for i in [3,6,9,13,16,19,23,26,30,34,41]:
        name = f'menu-{i:03}.ppm'
        with Image.open(cache/name) as a, Image.open(direct/name) as b:
            assert a.size == b.size == (960,544)
            delta = ImageChops.difference(a,b)
            peak = max(v for _,v in delta.getextrema())
            print(name, 'maximum channel difference', peak)
            if peak > 5:
                raise RuntimeError(f'{name} differs from direct drawing')
