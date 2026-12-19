"""Repeat the first official scenario setup and confirm a return to the list."""
import os,subprocess,sys
from pathlib import Path
from tempfile import TemporaryDirectory
player=Path(sys.argv[1]).resolve()/'run.sh'
repeats=16
with TemporaryDirectory() as work:
    for trial in range(4):
        p=subprocess.run([player,'--trace','CDDDDC'+'CCXCBBBB'*repeats],
                         cwd=work,env=dict(os.environ,CC_MATRIX_TEST='1'),
                         stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,timeout=240)
        log=p.stdout.splitlines()
        visits=log.count('Screen Scenarios')
        if p.returncode or visits!=repeats+1 or log.count('Screen Name')!=repeats:
            raise SystemExit('\n'.join(log[-30:]))
        print('Run',trial+1,'passed',visits-1,'returns to Official Scenarios')
