"""Verify final packed artwork and membership independently of the staging directory."""
import csv,io,struct,hashlib,sys,zipfile
from pathlib import Path
from xml.etree import ElementTree as ET
from PIL import Image

root=Path(__file__).resolve().parents[1]/'trophies'
def table(name):
    with (root/name).open(encoding='utf-8') as fp:
        return list(csv.DictReader(fp,delimiter='\t'))

def files(raw):
    for i in range(struct.unpack_from('>I',raw,16)[0]):
        name,off,n=struct.unpack_from('>32sQQ',raw,64*(i+1))
        yield name.rstrip(b'\0').decode(),raw[off:off+n]

def check(vpk,data):
    steam={row['api_name']:row['unlocked_sha256'] for row in table('steam-verified.tsv')}
    supplied={}
    for item in table('supplied.tsv'):
        key=item['api_name']
        raw=(root/'supplied'/item['file']).read_bytes()
        assert hashlib.sha256(raw).hexdigest()==item['sha256']
        image=Image.open(io.BytesIO(raw))
        if key=='A_connectthedots':assert image.format=='WEBP'
        else:assert image.format=='JPEG' and item['sha256']==steam[key]
        assert image.size==(64,64)
        supplied[key]=image.convert('RGBA')
    assert set(supplied)==set(steam)-{'A_coopmode'}
    with zipfile.ZipFile(data) as z:
        names=z.read('Evolved/Content/frontend/icons.txt').decode().splitlines()
        pixels=z.read('Evolved/Content/frontend/icons.rgba')
    assert 'A_coopmode' not in names and len(pixels)==len(names)*16384
    def tile(key):
        off=names.index(key)*16384
        return Image.frombytes('RGBA',(64,64),pixels[off:off+16384])
    for key,image in supplied.items():assert tile(key).tobytes()==image.tobytes(),key
    platinum=Image.open(root/'platinum.webp').convert('RGBA')
    assert tile('A_Fully_Evolved').tobytes()==platinum.resize((64,64),Image.Resampling.LANCZOS).tobytes()
    seen=set()
    ranks={r['key']:r['grade'] for r in table('grades.tsv') if r['location']!='excluded'}
    ranks['PACK1_COMPLETE']='G'
    with zipfile.ZipFile(vpk) as z:
        for i,tsv in enumerate(('vita.tsv','vita2.tsv'),1):
            pack=dict(files(z.read(f'sce_sys/trophy/CHOC00001_0{i}/TROPHY.TRP')))
            trophies=ET.fromstring(pack['TROP.SFM']).findall('trophy')
            for line in (root/tsv).read_text().splitlines():
                tid,number,key,grade=line.split('\t')
                assert key not in seen and key!='A_coopmode'
                seen.add(key)
                meta=trophies[int(tid)]
                assert int(meta.get('id'))==int(tid) and meta.get('ttype')==ranks[key]==grade
                assert meta.findtext('name')!='Co-Op Mode'
                actual=Image.open(io.BytesIO(pack[f'TROP{int(tid):03d}.PNG'])).convert('RGBA')
                if key=='A_Fully_Evolved':expected=platinum.resize((240,240),Image.Resampling.LANCZOS)
                else:expected=tile(key).resize((240,240),Image.Resampling.NEAREST)
                assert actual.tobytes()==expected.tobytes(),key
    assert seen==set(ranks) and set(supplied)<=seen and len(seen)==235
    print('PASS 16 Steam JPG hashes, supplied WebP, in-game platinum, 235 native images and grades, Co-Op Mode excluded')
if __name__=='__main__':check(*sys.argv[1:])
