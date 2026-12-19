"""Complete the port's icon bank from the secondary Unity atlas and local artwork."""
from pathlib import Path
import sys,struct,hashlib,io,csv
from PIL import Image

ROOT=Path(__file__).resolve().parents[1]/'trophies'
TILE=64*64*4

def verified_icons():
    with (ROOT/'steam-verified.tsv').open(encoding='utf-8',newline='') as f:
        return {(r['api_name'],Path(r['unlocked_url']).name):r['unlocked_sha256']
                for r in csv.DictReader(f,delimiter='\t')}

def check_local_icon(key,filename,data,verified):
    # Steam's CDN filenames are identifiers. Some are not hashes of the JPEG.
    digest=verified.get((key,filename))
    if digest is not None:
        valid=hashlib.sha256(data).hexdigest()==digest
    else:
        valid=hashlib.sha1(data).hexdigest()==Path(filename).stem
    if not valid:raise ValueError('Invalid icon '+key)
    with Image.open(io.BytesIO(data)) as icon:
        if digest and (icon.format!='JPEG' or icon.size!=(64,64)):
            raise ValueError('Unexpected icon format '+key)
        icon.load()
        return icon.convert('RGBA')

def console_tiles(data):
    import UnityPy
    from prefabs import text
    assets=UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    raw=assets[121857].get_raw_data()
    mat,n=struct.unpack_from('<qi',raw,36)
    info=assets[mat].read()
    assert info.m_Name=='Atlas_UI_Console_HD'
    texture=dict(info.m_SavedProperties.m_TexEnvs)['_MainTex'].m_Texture.deref().read()
    sheet=texture.image.convert('RGBA')
    tiles={}
    pos=48
    for _ in range(n):
        name,pos=text(raw,pos)
        x,y,w,h=struct.unpack_from('<4i',raw,pos)
        pos+=48
        if name.startswith('A_'):
            tiles[name]=sheet.crop((x,y,x+w,y+h))
    return tiles

def bake(data,stage,cache=None):
    front=stage/'sce_sys/frontend'
    names=(front/'icons.txt').read_text().splitlines()
    pixels=(front/'icons.rgba').read_bytes()
    if len(pixels)!=len(names)*TILE:raise ValueError('incomplete original icon bank')
    bank={k:pixels[i*TILE:(i+1)*TILE] for i,k in enumerate(names)}
    console=console_tiles(data)
    local=original=0
    additions={}
    verified=verified_icons()
    with (ROOT/'supplied.tsv').open(encoding='utf-8') as fp:
        supplied={r['api_name']:r for r in csv.DictReader(fp,delimiter='\t')}
    if set(supplied)!={k for k,_ in verified if k!='A_coopmode'}:
        raise ValueError('Incomplete supplied trophy set')
    for line in (ROOT/'icons.tsv').read_text().splitlines():
        key,source,url=line.split('\t')
        if key=='A_coopmode':continue
        if key in supplied:
            item=supplied[key]
            filename=Path(url).name
            path=cache/filename if cache else None
            if path and path.is_file():
                tile=check_local_icon(key,filename,path.read_bytes(),verified)
            else:
                raw=(ROOT/'supplied'/item['file']).read_bytes()
                if hashlib.sha256(raw).hexdigest()!=item['sha256']:raise ValueError('Corrupt artwork '+key)
                if key=='A_connectthedots':
                    with Image.open(io.BytesIO(raw)) as im:
                        if im.format!='WEBP' or im.size!=(64,64):raise ValueError('Bad Connect the Dots tile')
                        tile=im.convert('RGBA')
                else:
                    tile=check_local_icon(key,filename,raw,verified)
            local+=1
        elif source=='Atlas_UI_Console_HD':
            tile=console[key]
            original+=1
        else:raise ValueError('Missing artwork '+key)
        additions[key]=tile.resize((64,64),Image.Resampling.LANCZOS).tobytes()
    bank.pop('A_coopmode',None)
    bank.update(additions)
    # Keep the original game tile for the Pack 1 completion prerequisite.
    bank.setdefault("PACK1_COMPLETE",bank["A_Fully_Evolved"])
    bank["A_Fully_Evolved"]=Image.open(ROOT/"platinum.webp").convert("RGBA").resize((64,64),Image.Resampling.LANCZOS).tobytes()
    for line in (ROOT/'active.tsv').read_text().splitlines():
        key=line.split('\t')[1]
        if key=='A_coopmode':continue
        if not any(bank[key][3::4]):raise ValueError('Empty artwork '+key)
    (front/'icons.rgba').write_bytes(b''.join(bank.values()))
    (front/'icons.txt').write_text('\n'.join(bank)+'\n')
    print(f'Trophy art: {original} recovered, {local} supplied icons, no substitutions')

if __name__=='__main__':bake(*(Path(arg) for arg in sys.argv[1:]))
