"""Rebase the 01.08 prefab index and cover reader onto only the referenced bytes."""
from pathlib import Path
import re, struct, sys
stage, original, out = map(Path,sys.argv[1:])
assert stage.resolve()!=out.resolve()
names=['sharedassets0.assets','sharedassets0.assets.resS']
sources=[(original/n).open('rb') for n in names]
blobs=[bytearray(),bytearray()]
idx=bytearray((stage/'sce_sys/frontend/prefabs.bin').read_bytes())
assert idx[:4]==b'CPF1'
assert struct.unpack_from('<qq',idx,4)==tuple((original/n).stat().st_size for n in names)
pos=20
def get(fmt):
    global pos
    values=struct.unpack_from('<'+fmt,idx,pos)
    pos+=struct.calcsize('<'+fmt)
    return values[0] if len(values)==1 else values
def skip_text():
    global pos
    n=shift=0
    while True:
        b=get('B')
        n|=(b&127)<<shift
        if b<128:break
        shift+=7
        assert shift<35
    pos+=n
def copy(which,offset,n):
    f=sources[which]
    f.seek(offset)
    chunk=f.read(n)
    assert len(chunk)==n
    blobs[which].extend(chunk)
def span():
    p=pos
    off,n=get('qi')
    struct.pack_into('<q',idx,p,len(blobs[0]))
    copy(0,off,n)
for _ in range(get('i')):
    get('i');span();get('I')
for _ in range(get('i')):
    get('i');skip_text()
    p=pos
    off,stride,w,h,fmt,inline,*edges=get('q13i')
    which=0 if inline else 1
    struct.pack_into('<qi',idx,p,len(blobs[which])+(h-1)*w*4,w*4)
    for y in reversed(range(h)):copy(which,off-y*stride,w*4)
for _ in range(get('i')):
    for _ in range(get('i')):
        components=get('ii?i')[-1]
        span();span()
        for _ in range(components):
            get('B');span();skip_text();skip_text()
assert pos==len(idx)
header=(stage/'menu_index.h').read_text()
defines={k:int(v) for k,v in re.findall(r'#define (\w+) (\d+)u',header)}
new={'BACKGROUND_OFFSET':len(blobs[1])}
copy(1,defines['BACKGROUND_OFFSET'],32768)
width=defines['LOGO_WIDTH']*4
h=defines['LOGO_HEIGHT']
new.update(LOGO_OFFSET=len(blobs[1])+(h-1)*width,LOGO_STRIDE=width)
for y in reversed(range(h)):copy(1,defines['LOGO_OFFSET']-defines['LOGO_STRIDE']*y,width)
for k,v in new.items():header=header.replace(f'#define {k} {defines[k]}u',f'#define {k} {v}u')
struct.pack_into('<qq',idx,4,*map(len,blobs))
for name,blob in zip(names,blobs):
    dst=out/'data/PlagueIncEvolved_Data'/name
    dst.parent.mkdir(parents=True,exist_ok=True)
    if dst.resolve()==(original/name).resolve():raise ValueError('Refusing to overwrite original')
    dst.write_bytes(blob)
    print(name,len(blob))
(out/'menu_index.h').write_text(header)
(out/'sce_sys/frontend/prefabs.bin').write_bytes(idx)
