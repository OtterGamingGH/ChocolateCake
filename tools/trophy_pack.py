"""Generate the Vita v2 trophy archive and its one-to-one managed enum map."""
import hashlib,io,re,struct,sys
from pathlib import Path
from xml.etree import ElementTree as ET
from PIL import Image

COMM=('CHOC00001_01','CHOC00001_02')
ROOT=Path(__file__).resolve().parents[1]/'trophies'
def table(name):
    for line in (ROOT/name).read_text().splitlines():
        yield line.split('\t')

def read_set(stage,pack):
    index=next(line for line in (stage/'texts.tsv').read_text().splitlines() if line.startswith('Languages/en.txt\t'))
    start,size=map(int,index.split('\t')[-2:])
    with (stage/'texts.bin').open('rb') as f:
        f.seek(start)
        english=dict(re.findall(r'^"([^"]+)"\s*=\s*"(.*)";',f.read(size).decode('utf-8-sig'),re.M))
    english['STEAM_NanoVirus_Victory_Text']=english['STEAM_Nano_Virus_Victory_Text']
    catalog={int(i):(key,english.get(title,title),english.get(description,description)) for i,key,title,description in table('active.tsv')}
    catalog[145]=('A_Fully_Evolved','Fully Evolved','Unlock all other Trophies')
    catalog[65535]=('PACK1_COMPLETE','Trophy Pack 1 Complete','Unlock all trophies in Plague Inc Evolved Trophy Pack 1')
    selected=[]
    for tid,number,key,grade in table(('vita.tsv','vita2.tsv')[pack]):
        number=int(number)
        api,title,description=catalog[number]
        if api!=key or int(tid)!=len(selected) or grade not in ['B','S','G','P'] or key.startswith('A_MP_'):
            raise ValueError('Bad trophy mapping '+key)
        if 'STEAM_' in title+description or not title or not description:
            raise ValueError('Missing localization '+key)
        selected.append((number,key,title,description,grade))
    if len(set(r[0] for r in selected))!=len(selected) or not 1<=len(selected)<=128:
        raise ValueError('Bad native trophy count')
    return selected

def metadata(rows,localized,pack):
    root=ET.Element('trophyconf',version='1.1',platform='psp2',policy='large')
    ET.SubElement(root,'npcommid').text=COMM[pack]
    ET.SubElement(root,'trophyset-version').text='01.01'
    ET.SubElement(root,'parental-level',{'license-area':'default'}).text='0'
    if localized:
        ET.SubElement(root,'title-name').text='Plague Inc Evolved Trophy Pack '+str(pack+1)
        ET.SubElement(root,'title-detail').text=(ROOT/'title-detail.txt').read_text(encoding='utf-8').rstrip('\n')
    for i,(_,_,name,detail,grade) in enumerate(rows):
        element=ET.SubElement(root,'trophy',id=f'{i:03d}',hidden='no',ttype=grade,pid='000' if pack and i else '-1')
        if localized:
            ET.SubElement(element,'name').text=name
            ET.SubElement(element,'detail').text=detail
    ET.indent(root,space=' ')
    return b'<!--Sce-Np-Trophy-Signature: '+b'x'*320+b'-->\n'+ET.tostring(root,encoding='utf-8')+b'\n'

def archive(files):
    blob=bytearray(64*(1+len(files)))
    for i,(name,body) in enumerate(files.items(),1):
        blob.extend(bytes(-len(blob)%16))
        struct.pack_into('>32sQQI12x',blob,i*64,name.encode('ascii'),len(blob),len(body),0)
        blob.extend(body)
    struct.pack_into('>IIQIII',blob,0,0xDCA24D00,2,len(blob),len(files),64,0)
    blob[28:48]=hashlib.sha1(blob).digest()
    return blob

def png(im):
    stream=io.BytesIO()
    im.convert('RGBA').save(stream,format='PNG',compress_level=7)
    return stream.getvalue()

def build(stage):
    packs=[read_set(stage,i) for i in range(2)]
    rows=packs[0]+packs[1]
    ids=[row[0] for row in rows]
    if len(packs[0])!=128 or ids[128:130]!=[145,65535] or len(set(ids))!=len(ids) or [r[0] for r in rows if r[-1]=='P']!=[145]:
        raise ValueError('Unsafe trophy ordering')
    expected={int(i) for i,key,*_ in table('active.tsv') if not key.startswith('A_MP_') and int(i) not in (137,147,250)}
    if expected!=set(ids)-{65535}:raise ValueError('Unexpected pack coverage')
    root=stage/'sce_sys'
    names=(root/'frontend/icons.txt').read_text().splitlines()
    data=(root/'frontend/icons.rgba').read_bytes()
    if len(data)!=len(names)*16384:raise ValueError('Bad icon bank')
    title=Image.open(ROOT/'banner.webp').convert('RGBA')
    if title.size!=(320,176):raise ValueError('Bad banner')
    platinum=Image.open(ROOT/'platinum.webp').convert('RGBA')
    for pack,entries in enumerate(packs):
        files={'TROPCONF.SFM':metadata(entries,False,pack),'TROP.SFM':metadata(entries,True,pack),'ICON0.PNG':png(title)}
        for ident,(enum,key,*_) in enumerate(entries):
            if enum==145:
                tile=platinum.resize((240,240),Image.Resampling.LANCZOS)
            else:
                offset=names.index(key)*16384
                tile=Image.frombytes('RGBA',(64,64),data[offset:offset+16384]).resize((240,240),Image.Resampling.NEAREST)
            if not tile.getbbox():raise ValueError('Invisible icon '+key)
            files[f'TROP{ident:03d}.PNG']=png(tile)
        path=root/'trophy'/COMM[pack]/'TROPHY.TRP'
        path.parent.mkdir(parents=True,exist_ok=True)
        path.write_bytes(archive(files))
        print('Packed',COMM[pack],len(entries),'trophies,',path.stat().st_size,'bytes')
    (stage/'cc_trophies.h').write_text('// Generated from both trophy tables. Array position is the combined ID.\n'
        'static const unsigned short cc_award_ids[]={'+','.join(map(str,ids))+'};\n'
        'enum { CC_FIRST_COUNT=128, CC_PLATINUM=128, CC_GATE=129, CC_TROPHY_COUNT=sizeof(cc_award_ids)/sizeof(cc_award_ids[0]), CC_SECOND_COUNT=CC_TROPHY_COUNT-128 };\n')

if __name__=='__main__':build(Path(sys.argv[1]))
