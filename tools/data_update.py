"""Write a verified overlay ZIP for an existing external pack. Never touch saves."""
import hashlib,sys,zipfile
from pathlib import Path
MARK='Evolved/Content/pack.id'
LIST='Evolved/files.sha256'

def verify(base,overlay,expected):
    members=set(overlay.namelist())
    if set(expected.namelist())!=set(base.namelist())|members:
        raise ValueError('This update would leave obsolete files')
    def read(key):
        return (overlay if key in members else base).read(key)
    manifest=read(LIST)
    if manifest!=expected.read(LIST) or read(MARK)!=expected.read(MARK):raise ValueError('Invalid metadata')
    if hashlib.sha256(manifest).hexdigest()!=read(MARK).split()[1].decode():raise ValueError('Wrong digest')
    for line in manifest.decode().splitlines():
        sha,name=line.split('  ',1)
        if hashlib.sha256(read('Evolved/'+name)).hexdigest()!=sha:raise ValueError('Invalid '+name)
    print('Verified overlaid data against the full release')

def update(old,new,dest):
    with zipfile.ZipFile(old) as a,zipfile.ZipFile(new) as b:
        with zipfile.ZipFile(dest,'x',zipfile.ZIP_DEFLATED,compresslevel=7) as z:
            for info in b.infolist():
                key=info.filename
                if key in a.NameToInfo and a.getinfo(key).CRC==info.CRC and a.getinfo(key).file_size==info.file_size:continue
                if not key.startswith(('Evolved/Content/','Evolved/Runtime/','Evolved/licenses/')) and key!=LIST:
                    raise ValueError('Non-payload file')
                print(key)
                z.writestr(key,b.read(info))
        with zipfile.ZipFile(dest) as patch:verify(a,patch,b)
if __name__=='__main__':update(*map(Path,sys.argv[1:]))
