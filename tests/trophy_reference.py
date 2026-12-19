"""Compare structural invariants of real Vita trophy packages, without extracting assets."""
from pathlib import Path
import struct,hashlib,zipfile,sys,xml.etree.ElementTree as ET
def check(path,name):
    with zipfile.ZipFile(path) as z:
        assert z.testzip() is None
        data=z.read(name)
        sfo=z.read('sce_sys/param.sfo')
    # The NP communication ID can differ from the shell title ID, as in HRM.
    _,_,keys,values,total=struct.unpack_from('<5I',sfo)
    title=None
    for i in range(total):
        k,fmt,n,cap,v=struct.unpack_from('<HHIII',sfo,20+16*i)
        if sfo[keys+k:].split(b'\0',1)[0]==b'TITLE_ID':
            title=sfo[values+v:values+v+n].rstrip(b'\0').decode()
    assert title and len(title)==9
    magic,ver,size,num,step,flags,digest=struct.unpack_from('>IIQIII20s',data)
    assert (magic,ver,size,step,flags)==(0xdca24d00,2,len(data),64,0)
    assert hashlib.sha1(data[:28]+bytes(20)+data[48:]).digest()==digest
    files={}
    for i in range(num):
        raw,start,length,opt=struct.unpack_from('>32sQQI',data,64+i*step)
        key=raw.rstrip(b'\0').decode()
        assert key not in files and start%16==0 and start+length<=size
        files[key]=data[start:start+length]
    assert list(files)[:2]==['TROPCONF.SFM','TROP.SFM']
    for key in ('TROPCONF.SFM','TROP.SFM'):
        assert files[key].startswith(b'<!--Sce-Np-Trophy-Signature: '+b'x'*320+b'-->')
        doc=ET.fromstring(files[key])
        comm=doc.findtext('npcommid')
        assert name=='sce_sys/trophy/'+comm+'/TROPHY.TRP'
        if title=='CHOC00001':assert comm in ('CHOC00001_01','CHOC00001_02')
        assert doc.get('platform')=='psp2' and doc.get('version')=='1.1'
        ids={int(i.get('id')) for i in doc.findall('trophy')}
        assert ids==set(range(len(ids))) and 0<len(ids)<=128
        for i in ids:
            assert struct.unpack_from('>II',files[f'TROP{i:03d}.PNG'],16)==(240,240)
    assert struct.unpack_from('>II',files['ICON0.PNG'],16)==(320,176)
    print(Path(path).name,title,comm,len(ids),'trophies, PASS',hashlib.sha256(Path(path).read_bytes()).hexdigest())
for f in sys.argv[1:]:
    with zipfile.ZipFile(f) as z:
        names=[k for k in z.namelist() if k.endswith('/TROPHY.TRP')]
    assert names
    for name in names:check(f,name)
