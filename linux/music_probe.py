"""Start every score, save, resume from Pause and check the streaming reader."""
from pathlib import Path
import tempfile,subprocess,shutil,hashlib
player=Path(__file__).resolve().parent
assets=player/('Evolved/Content' if (player/'cc_data_list.h').is_file() else 'sce_sys')
out=Path(tempfile.mkdtemp(prefix='music-check.',dir=Path.cwd()))
print('Music evidence in',out,flush=True)
seen=set();failures=0
for k,(name,buttons) in enumerate([('standard','CC'),('neurax','CX'),('necroa','CXD'),('simian','CXDD'),('vampire','CXDDD'),('xenolith','CXU'),('cure','CDDC')],1):
    audio=assets/'media'/(name+'_music.pcm')
    digest=hashlib.sha256(audio.read_bytes()).hexdigest()
    assert digest not in seen and audio.stat().st_size>48000*4*150
    seen.add(digest)
    # Xenolith starts on impact. Save before its day-four crater popup can
    # consume Pause. The other routes need time to show their opening dialog.
    settle='..' if name=='xenolith' else '......C..'
    proc=subprocess.run([player/'run.sh','--trace',buttons+'CXCCE'+settle+'PDDCCUCCDC...'],cwd=out,text=True,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,timeout=140)
    s=proc.stdout
    (out/(name+'.log')).write_text(s)
    passed=(not proc.returncode and s.count('Score %d '%k)==2 and 'Audio stream '+name+'_music opened' in s and 'Saved on day' in s and 'Restored Classic campaign' in s and ' missing' not in s.lower().replace('scenario missing file',''))
    failures+=int(not passed)
    print(name,'PASS' if passed else 'FAIL',digest,flush=True)
    for line in s.splitlines():
        if line.startswith('Probe output in '):
            folder=Path(line[16:])
            if passed and folder.parent==out and folder.name.startswith('evolved-check.'):shutil.rmtree(folder)
if failures:raise SystemExit(1)
