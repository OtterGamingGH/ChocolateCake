#!/usr/bin/env python3
"""Exercise the actual SDL menu using the packaged player and fresh save directories."""
import csv, subprocess, sys, tempfile, shutil, os
from pathlib import Path
player=Path(__file__).resolve().parent
assets=player/('Evolved/Content' if (player/'cc_data_list.h').is_file() else 'sce_sys')
output=Path(tempfile.mkdtemp(prefix='menu-check.',dir=Path.cwd()))
print('Menu evidence in',output,flush=True)
rows=[]
def read(name):
    with (assets/'frontend'/name).open() as f:return list(csv.reader(f,delimiter='\t',quoting=csv.QUOTE_NONE))
def check(name,keys,expected,require=()):
    run=subprocess.run([player/'run.sh','--trace',keys],cwd=output,env=dict(os.environ,CC_TRACE_WINS='all' if name=='all-classic' else 'two' if name=='picker-Plague' else ''),stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,timeout=140)
    lines=run.stdout.splitlines()
    (output/(name+'.log')).write_text(run.stdout)
    folder=next((Path(s[16:]) for s in lines if s.startswith('Probe output in ')),None)
    events=[];frame=0
    for s in lines:
        if s.startswith('Input '):frame=int(s.split()[1])
        if s.startswith(('Picker ','Screen ','Overlay ','Disease tab ','Report ')):
            events.append((frame,s))
    targets=expected.split('|')
    pos=0
    for i,(frame,s) in enumerate(events):
        if pos<len(targets) and s==targets[pos]:pos+=1
        capture=folder/('menu-%03d.ppm'%frame)
        if capture.is_file() and s not in ('Screen Map','Overlay Map'):
            dest=output/(s.replace(' ','-')+'.ppm')
            if not dest.exists():shutil.copyfile(capture,dest)
    failed=run.returncode or pos!=len(targets) or 'Campaign setup failed' in run.stdout or 'Unhandled Exception' in run.stdout
    for marker in require:
        if marker not in run.stdout:
            print(name,'missing',marker)
            failed=True
    print(name,'FAIL'  if failed else 'PASS',str(pos)+'/'+str(len(targets)),targets[pos:pos+1],flush=True)
    rows.append([name,keys,'FAIL' if failed else 'PASS',' | '.join(s for _,s in events)])
    with (output/'routes.csv').open('w',newline='') as f:
        writer=csv.writer(f);writer.writerow(['Path','Inputs','Status','Observed transitions']);writer.writerows(rows)
    if folder and folder.resolve().parent==output and folder.name.startswith('evolved-check.') and not failed:shutil.rmtree(folder)
def front(seq):return '|'.join('Screen '+s for s in seq.split())
classic=['Bacteria','Virus','Fungus','Parasite','Prion','Nano-Virus','Bio-Weapon']
special=['Neurax Worm','Necroa Virus','Simian Flu','Shadow Plague','Xenolith']
for page,start,items in [('Plague','CC',classic[:3]+[special[0]]+classic[3:5]+[special[1]]+classic[5:]+special[2:]),('Special','CX',special),('Cure','CDDC',classic+['Frozen Virus']),('Speed','CDDDC',classic+special)]:
    path=list(range(len(items)))+[0,len(items)-1,len(items)-1]
    expected=['Picker %s %d %s'%(page,i,items[i]) for i in path]
    expected.insert(-1,'Screen Genes')
    check('picker-'+page,start+'D'*len(items)+'UCB','|'.join(expected))
check('title','DCBDCDDCBBDCCBBDCBDCB',front('Title Load Title Stats Trophies Stats Title Options Settings Options Title Help Title Exit Title'),['Original CMainStartSubScreen.Quit'])
check('audio-sliders','DDDCCLDLDLBB',front('Options Settings Options Title'),
      ['Original audio '+channel+' 90% thumb=324' for channel in ('Master','Music','SFX')])
check('cure-options','CDDCCXCCEPDDDDCCLBB','Overlay Pause|'+front('Options Settings Options Map'),
      ['Original audio Master 90% thumb=324'])
check('settings','DDDCCB'+'DCB'*4+'B',front('Options '+'Settings Options '*5+'Title'))
check('help','DDDDCDC'+'D'*8+'BDCB',front('Help Guide Help Credits Help'))
check('info-pages','DDDDCCBDDDCBDCDBB',front('Help Report Help Privacy Help Licenses Help Title'))
check('tutorial','CYCBDCE',front('Single Tutorial Guide Tutorial Map'))
check('outbreak-start','CDCCCCC..',front('Single Outbreak Loadout Difficulty Name Map'),['Outbreak seed=','type:Outbreak'])
check('outbreak','CDCCBB',front('Single Outbreak Loadout Outbreak Single'))
check('custom','CUCB',front('Single Custom Single'))
check('speed','CDDDCCXCEXB',front('Single Speed Genes Name Map')+'|Overlay Evolution|Disease tab Overview')
check('classic','CCCXCCE......CXERRRBYRRRBU',front('Single Plague Genes Difficulty Name Map')+'|Overlay Evolution|Disease tab Overview|Disease tab Transmission|Disease tab Symptoms|Disease tab Abilities|Overlay World|Report World|Report Country|Report Country ranking|Report Graphs|Overlay News')
check('pause','CCCXCCEPDDDDCCBBDCCBBB', 'Overlay Pause|'+front('Options Settings Options Map Help Guide Help Map')+'|Overlay Map')
check('save-load','CCCXCCE......C..PDDCDCUCDCDC','Overlay Pause|'+front('Save Map Load Replace Load Map'),['Original CMainLoadSubScreen.OnClickConfirm'])
check('overwrite','CCCXCCE......C..PDDCCCCDC','Overlay Pause|'+front('Save Map Save Replace Map'),['Original CPauseSaveSubScreen.OnClickConfirm'])
check('restart','CCCXCCEPDDDCDC','Overlay Pause|Overlay Confirm|'+front('Plague Map'),['Original CPauseMainSubScreen.Restart','Sea flow uniforms phaseA='])
check('manifest','CDDDDCYBDDDDDDCCCECCCC',front('Scenarios Info Scenarios Difficulty Name Map')+'|Overlay Manifest')
check('special','CX'+'CXCB'+'BB'+'R'+'CXCB'+'BB'+'R'+'CXCB'+'BB'+'R'+'CXCB'+'BB'+'R'+'CXCCEQ',front('Special '+'Genes Difficulty Name Difficulty Genes Special '*4+'Genes Difficulty Name Map')+'|Overlay Actions')
check('cure','CDDC'+('CXCBBBR'*7)+'CXCCEX',front('Cure '+'Genes Difficulty Name Difficulty Genes Cure '*7+'Genes Difficulty Name Map')+'|Overlay Evolution')
check('all-classic','CC'+'CRRRRXCBBBR'*11+'CRRRRXUCBDCBDCBDCB',front('Plague '+'Genes Difficulty Name Difficulty Genes Plague '*11+'Genes Difficulty Name Difficulty Name Difficulty Name Difficulty Name Difficulty'))
check('all-speed','CDDDC'+'CXBBD'*11+'CXBB',front('Speed '+'Genes Name Genes Speed '*12))
check('scenario-special','CDDDDCDDDCLCCXCB BBBB'.replace(' ',''),front('Scenarios Plague Special Genes Difficulty Name Difficulty Genes Special Plague Scenarios'))
check('cure-quit','CDDCCXCCEPUCBB','Overlay Pause|Overlay Confirm|Overlay Map',['Original CPauseMainSubScreen.Quit saved=False'])
check('saved-quit','CCCXCCE......C..PDDCCDDDDCBB','Overlay Pause|Screen Save|Screen Map|Overlay Confirm|Overlay Map',['Original CPauseMainSubScreen.Quit saved=True'])
check('quit-cancel','CCCXCCEPUCBB','Overlay Pause|Overlay Confirm|Overlay Map')
rules={r[0]:r[1:] for r in read('rules.tsv')}
catalog=sorted([r for r in read('scenarios.tsv') if r[2]!='cure'],key=lambda r:r[1])
for start in range(0,len(catalog),6):
    seq='CDDDDC'+'D'*start; expected=['Scenarios']
    for i,r in enumerate(catalog[start:start+6]):
        if i:seq+='D'
        steps=[]
        if r[2] in ('','0','!special'):steps.append('Plague')
        if rules[r[0]][0]!='-1':steps.append('Genes')
        steps.extend(['Difficulty','Name'])
        seq+=''.join('X' if j and steps[j-1]=='Genes' else 'C' for j in range(len(steps)))+'B'*len(steps)
        expected+=steps+steps[-2::-1]+['Scenarios']
    check('official-%02d'%start,seq,front(' '.join(expected)))
required=set(front('Title Single Load Options Help Exit Map Plague Trophies Settings Difficulty Scenarios Special Cure Guide Genes Name Speed Custom Tutorial Stats Privacy Licenses Report Outbreak Loadout Credits Info Save Replace').split('|'))
seen={s for r in rows for s in r[3].split(' | ')}
print('Missing front-end pages:',sorted(required-seen))
if required-seen or any(r[2]=='FAIL' for r in rows):sys.exit(1)
print('All',len(rows),'routes passed, including setup and back for',len(catalog),'official scenarios.')
