"""Verify the shipped archives and exercise the shared startup check on Linux."""
from pathlib import Path
from zipfile import ZipFile
from tempfile import TemporaryDirectory
import hashlib, subprocess, argparse, os, struct, zlib

def check(ok,what):
    if not ok: raise RuntimeError(what)

def segments(b):
    # vita-make-fself uses its ELF program table and one SELF record per segment.
    check(b[:4]==b'SCE\0','Invalid SELF')
    elf,_,_,info=struct.unpack_from('<QQQQ',b,0x40)
    check(b[elf:elf+4]==b'\x7fELF','Missing embedded ELF')
    count=struct.unpack_from('<H',b,elf+44)[0]
    for i in range(count):
        off,n,compression,_=struct.unpack_from('<QQQQ',b,info+32*i)
        if not n:continue
        chunk=b[off:off+n]
        yield zlib.decompress(chunk) if compression==2 else chunk

def verify(vpk,data):
    with ZipFile(vpk) as z:
        check(z.testzip() is None,'VPK CRC')
        check(set(z.namelist())=={'eboot.bin','sce_sys/param.sfo','sce_sys/icon0.png','sce_sys/pic0.png','sce_sys/trophy/CHOC00001_01/TROPHY.TRP','sce_sys/trophy/CHOC00001_02/TROPHY.TRP',
              *('sce_sys/livearea/contents/'+f for f in ('bg0.png','startup.png','template.xml'))},'VPK contents')
        image=b''.join(segments(z.read('eboot.bin')))
        for x in [b'app0:/sce_sys/',b'app0:/lib',b'app0:/etc',b'app0:/Managed']:
            check(x not in image,'Stale launch path '+str(x))
        for x in [b'Content/media/%s.pcm', b'Content/frontend/ngui.bin', b'Runtime/lib/mono/4.5',
                  b'Runtime/Managed/Player.exe',b'Runtime/etc']:
            check(b'ux0:data/Evolved/'+x in image,'Missing launch path '+str(x))
        print('Launcher PASS, nine files and external SELF paths')
    with ZipFile(data) as z:
        man=z.read('Evolved/files.sha256')
        mark=z.read('Evolved/Content/pack.id')
        check(mark in image and mark.split()[1].decode()==hashlib.sha256(man).hexdigest(),'Mismatched VPK and data')
        paths={'Evolved/Content/pack.id','Evolved/files.sha256'}
        for row in man.decode().splitlines():
            sha,key=row.split('  ',1)
            check(key.startswith(('Content/','Runtime/','licenses/')) and '..' not in key.split('/'),'Unsafe data path')
            with z.open('Evolved/'+key) as f:
                check(hashlib.file_digest(f,'sha256').hexdigest()==sha,key)
            paths.add('Evolved/'+key)
        check(paths==set(z.namelist()) and len(paths)==len(z.infolist()),'Unexpected data entries')
        print('Matching data PASS,',len(paths)-2,'payload files and no save paths')

def simulate(folder):
    # Only ever change disposable copies. Keep a sentinel at the old save path.
    folder=folder.resolve()
    with TemporaryDirectory() as tmp:
        base=Path(tmp)
        work=base/'ux0:data/Evolved'
        work.mkdir(parents=True)
        save=work/'classic-0.sav'
        save.write_bytes(b'preserve this save')
        env=dict(os.environ, LD_LIBRARY_PATH=str(folder/'lib'))
        def fail(label,bad):
            p=subprocess.run([folder/'player',folder/'lib',folder/'etc',
                             'ux0:data/Evolved/Runtime/Managed/Player.exe','--probe'],
                             cwd=base,env=env,capture_output=True,timeout=10)
            check(p.returncode==11 and bad.encode() in p.stderr,(label,p.returncode,p.stderr[:200]))
            check(save.read_bytes()==b'preserve this save','Save modified')
            print(label,'PASS')
        fail('Missing pack','Content/pack.id')
        for path in (folder/'Evolved').rglob('*'):
            if not path.is_file():continue
            local=work/path.relative_to(folder/'Evolved')
            local.parent.mkdir(exist_ok=True,parents=True)
            local.symlink_to(path)
        # Replacing a symlink after unlinking it never edits the input archive.
        for key,label in [('Content/pack.id','Wrong pack'),('Content/media/standard_music.pcm','Truncated music'),
                          ('Content/media/intro.mp4','Missing movie'),('Content/frontend/controllers.bin','Missing menu'),('Runtime/Managed/Player.exe','Missing player'),
                          ('Runtime/lib/mono/4.5/mscorlib.dll','Missing Mono')]:
            local=work/key
            target=local.readlink()
            local.unlink()
            if key.endswith('.id'):local.write_bytes(b'?'*target.stat().st_size)
            if key.endswith('.pcm'):local.write_bytes(b'!')
            fail(label,key)
            local.unlink(missing_ok=True)
            local.symlink_to(target)

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('vpk',type=Path)
    p.add_argument('data',type=Path)
    p.add_argument('--probe',type=Path)
    opt=p.parse_args()
    verify(opt.vpk,opt.data)
    if opt.probe:simulate(opt.probe)
