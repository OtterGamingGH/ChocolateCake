"""Check packed NP files, bit 127, duplicate/offline awards and optional Linux replay."""
import hashlib,io,struct,subprocess,sys,zipfile,os
from pathlib import Path
from tempfile import TemporaryDirectory
from xml.etree import ElementTree as ET
from PIL import Image
root=Path(__file__).resolve().parents[1]
def test(vpk,stage,pack):
    comm="CHOC00001_0"+str(pack+1)
    with zipfile.ZipFile(vpk) as z:
        data=z.read(f'sce_sys/trophy/{comm}/TROPHY.TRP')
    magic,version,size,num,step,flags,digest=struct.unpack_from('>IIQIII20s',data)
    assert (magic,version,size,step,flags)==(0xDCA24D00,2,len(data),64,0)
    assert hashlib.sha1(data[:28]+bytes(20)+data[48:]).digest()==digest
    files={}
    last=64*(num+1)
    for i in range(num):
        name,start,n,f=struct.unpack_from('>32sQQI',data,64*(i+1))
        key=name.rstrip(b'\0').decode()
        assert key not in files and start>=last and start%16==0 and n and start+n<=len(data) and not f
        files[key]=data[start:start+n]
        last=start+n
    assert last==len(data)
    local,config=(ET.fromstring(files[k]) for k in ('TROP.SFM','TROPCONF.SFM'))
    assert local.findtext('npcommid')==config.findtext('npcommid')==comm
    rows=[x.split('\t') for x in (root/('trophies/vita2.tsv' if pack else 'trophies/vita.tsv')).read_text().splitlines()]
    assert len(rows)==len(local.findall('trophy'))==len(config.findall('trophy'))==(107 if pack else 128)==num-3
    assert local.findtext('title-detail')==(root/'trophies/title-detail.txt').read_text(encoding='utf-8').rstrip('\n')
    assert local.findtext('trophyset-version')==config.findtext('trophyset-version')=='01.01'
    assert local.findtext('title-name')=='Plague Inc Evolved Trophy Pack '+str(pack+1)
    banner=Image.open(io.BytesIO(files['ICON0.PNG']))
    assert banner.size==(320,176) and banner.tobytes()==Image.open(root/'trophies/banner.webp').convert('RGBA').tobytes()
    for i,(entry,compact,mapping) in enumerate(zip(local.findall('trophy'),config.findall('trophy'),rows)):
        attrs=entry.attrib
        assert attrs==compact.attrib and int(attrs['id'])==i==int(mapping[0]) and attrs['ttype']==mapping[3]
        assert attrs['pid']==('000' if pack and i else '-1')
        assert (attrs['ttype']=='P')==(pack==1 and not i)
        if pack and i==0:
            assert entry.findtext('name')=='Fully Evolved' and entry.findtext('detail')=='Unlock all other Trophies'
            assert Image.open(io.BytesIO(files['TROP000.PNG'])).tobytes()==Image.open(root/'trophies/platinum.webp').convert('RGBA').resize((240,240),Image.Resampling.LANCZOS).tobytes()
        for k in ['name','detail']:
            assert entry.findtext(k) and 'STEAM_' not in entry.findtext(k)
        tile=Image.open(io.BytesIO(files[f'TROP{i:03d}.PNG']))
        assert tile.size==(240,240) and tile.mode=='RGBA' and tile.getbbox()
    print(comm,len(rows),'IDs, TRP digest, offsets, localization and PNG checks passed')
    if not pack:return
    with TemporaryDirectory() as work:
        native=Path(work)/'queue'
        subprocess.run(['cc','-std=c11','-Wall','-Werror','-I'+str(stage),'-I'+str(root/'vita'),root/'tests/trophy_queue.c','-o',native],check=True)
        subprocess.run([native],check=True)

def replay(probe):
    probe=probe.resolve()
    with TemporaryDirectory() as work:
        profile=Path(work)/'ux0:data/Evolved'
        awards=profile/'trophies'
        awards.mkdir(parents=True)
        for key in ['Content','Runtime']:(profile/key).symlink_to(probe/'Evolved'/key)
        for n in ('27','027','243','-1','65563','145','250','broken','255'):
            (awards/(n+'.award')).touch()
        env=dict(os.environ,CC_TRACE_AWARDS='1',LD_LIBRARY_PATH=str(probe/'lib'),MONO_PATH=str(probe/'lib/mono/4.5'),MONO_CFG_DIR=str(probe/'etc'),SDL_VIDEODRIVER='offscreen',SDL_AUDIODRIVER='dummy',LIBGL_ALWAYS_SOFTWARE='1')
        result=subprocess.run([probe/'player',probe/'lib',probe/'etc','ux0:data/Evolved/Runtime/Managed/Player.exe','--trace','DDCDDCBB'],cwd=work,env=env,capture_output=True,text=True,timeout=90)
        lines=(result.stderr+result.stdout).splitlines()
        assert not result.returncode,lines[-10:]
        events=sorted([row for row in lines if row.startswith('Local award')])
        assert events==sorted(['Local award 27','Local award 243','Local award 255']),events
        assert any('Screen Trophies' in row for row in lines),lines[-12:]
        print('Linux managed award replay and Trophies screen passed')
if __name__=='__main__':
    for pack in (0,1):test(Path(sys.argv[1]),Path(sys.argv[2]),pack)
    if len(sys.argv)>3:replay(Path(sys.argv[3]))
