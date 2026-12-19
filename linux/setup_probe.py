"""Check the real name and gene fields, including what survives setup."""
from pathlib import Path
import os, subprocess, tempfile

launcher=Path(__file__).resolve().with_name('run.sh')
def run(test, keys, text, expected, unlocked=False, inserted=False):
    env=dict(os.environ,CC_TRACE_TEXT=text,CC_TRACE_GENES='bonus_dna' if unlocked else '',CC_TRACE_WINS='')
    with tempfile.TemporaryDirectory(prefix='cc-setup-') as tmp:
        proc=subprocess.run([launcher,'--trace',keys],env=env,cwd=tmp,stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT,text=True,timeout=60)
        log=proc.stdout
        if proc.returncode or 'Screen Map' not in log:
            raise RuntimeError(test+' failed before campaign start\n'+log[-1200:])
        out=next(x.split(' in ',1)[1] for x in log.splitlines() if x.startswith('Probe output in '))
        data=Path(out)/'ux0:data/Evolved'
        name=(data/'CGSName-lastBACTERIA').read_text()
        genes=(data/'CGSGene-BACTERIA').read_text().splitlines()
        gene='bonus_dna' if inserted else ''
        if name!=expected or genes!=[gene,'','','',''] or ('Setup: '+expected+' / genes '+gene) not in log:
            raise AssertionError((test,name,genes,log[-600:]))
        print(test,'PASS',flush=True)

if __name__=='__main__':
    run('accept','CCCXCLNCC','Test X','Test X')
    run('cancel','CCCXCLNBC','Discard','PAX-12')
    run('blank','CCCXCLNCC','   ','PAX-12')
    run('unicode','CCCXCLNCC','ŽΩ-12','ŽΩ-12')
    run('backspace','CCCXCLNZCC','Ax🧬','Ax')
    run('length','CCCXCLNCC','12345678901234567890EXTRA','12345678901234567890')
    run('surrogate boundary','CCCXCLNCC','1'*19+'🧬','1'*19)
    run('reopen and cancel','CCCXCLNCRNZBC','Keep','Keep')
    run('insert','CCCCCCXCC','','PAX-12',True,True)
    run('remove','CCCCCCCXCC','','PAX-12',True)
    run('locked','CCCCCCXCC','','PAX-12')
