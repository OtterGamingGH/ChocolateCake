"""Write a new project source snapshot, then compare every archived file."""
import argparse, hashlib, re, zipfile
from pathlib import Path

def checkpoint(label, folder):
    if not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9._-]*', label):
        raise ValueError('Use a filename-safe version and change label')
    src=Path(__file__).resolve().parents[1]
    folder=folder.resolve()
    if folder==src or src in folder.parents:
        raise ValueError('Save backups outside the source directory')
    folder.mkdir(exist_ok=True,parents=True)
    name=folder/('ChocolateCake-'+label+'.zip')
    skip={'.git','__pycache__','.pytest_cache'}
    files={p.relative_to(src).as_posix():p for p in sorted(src.rglob('*'))
           if p.is_file() and not skip.intersection(p.parts) and p.suffix not in ('.pyc','.pyo')}
    with zipfile.ZipFile(name,'x',zipfile.ZIP_DEFLATED) as z:
        for path,file in files.items():
            z.write(file,'ChocolateCake/'+path)
    with zipfile.ZipFile(name) as z:
        for path,file in files.items():
            if z.read('ChocolateCake/'+path)!=file.read_bytes():
                raise RuntimeError('Source changed during backup: '+path)
    print(name.name,len(files),'files verified',hashlib.sha256(name.read_bytes()).hexdigest())

if __name__=='__main__':
    args=argparse.ArgumentParser(description=__doc__)
    args.add_argument('label')
    args.add_argument('--out',type=Path,default=Path(__file__).resolve().parents[2])
    opts=args.parse_args()
    checkpoint(opts.label,opts.out)
