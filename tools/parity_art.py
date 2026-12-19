"""Export compact original UI artwork, scenario metadata and cloud/water materials."""
import re
import struct
import sys
from pathlib import Path
from PIL import Image
import UnityPy
from menu_index import logo_region
from prefabs import text

def bake(data, stage):
    objects = UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    ui = stage/'sce_sys/frontend'
    media = stage/'sce_sys/media'
    sheet,(lx,ly,lw,lh)=logo_region(objects)
    logo=sheet.image.crop((lx,ly,lx+lw,ly+lh)).convert('RGBA')
    logo.thumbnail((384,144),Image.Resampling.LANCZOS)
    canvas=Image.new('RGBA',(384,144))
    canvas.paste(logo,((384-logo.width)//2,(144-logo.height)//2))
    (ui/'title-logo.rgba').write_bytes(canvas.tobytes())
    packed = (stage/'texts.bin').read_bytes()
    names = set('Bacteria Virus Fungus Parasite Prion Nano_virus Bio_weapon Neurax Necroa Simian_flu Vampire Frozen_virus Locked_Icon Hex_Evolved Hex_Unevolved Hex_Expensive Hex_Future Frame_Hex'.lower().split())
    scenarios = []
    for line in (stage/'texts.tsv').read_text().splitlines()[1:]:
        key, _, _, offset, length = line.split('\t')
        body = packed[int(offset):int(offset)+int(length)].decode('utf-8-sig','replace')
        names.update(x.strip().lower() for x in re.findall(r'(?im)^\s*(?:base_graphic|graphic_overlay|scen_icon):([^\r\n]+)',body.replace('\r','\n')))
        if key.startswith('OfficialScenarios/') and key.endswith('/scenario.txt'):
            fields = dict((k.strip(),v.strip()) for k,v in (s.split(':',1) for s in body.splitlines() if ':' in s))
            scenarios.append([key.split('/')[1][:-9]]+[fields.get('scen_'+k,'') for k in ('title','plague_type','icon','description','nexus')])
    (ui/'scenarios.tsv').write_text(''.join('\t'.join(s.replace('\t',' ').replace('\\n',' ') for s in row)+'\n' for row in scenarios))
    index = []
    found = set()
    with (ui/'icons.rgba').open('wb') as dest:
        for atlas in (85266,85183,85204,115090):
            raw=objects[atlas].get_raw_data()
            mat,count=struct.unpack_from('<qi',raw,36)
            source=dict(objects[mat].read().m_SavedProperties.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image.convert('RGBA')
            at=48
            for i in range(count):
                key,at=text(raw,at)
                x,y,w,h=struct.unpack_from('<4i',raw,at)
                at+=48
                k=key.lower()
                if k in found or (atlas!=115090 and k not in names):continue
                found.add(k)
                tile=source.crop((x,y,x+w,y+h))
                if mat in (219,221,223):tile=Image.frombytes("RGBa",tile.size,tile.tobytes()).convert("RGBA")
                tile.thumbnail((64,64),Image.Resampling.LANCZOS)
                canvas=Image.new('RGBA',(64,64))
                canvas.paste(tile,((64-tile.width)//2,(64-tile.height)//2))
                index.append(key)
                dest.write(canvas.tobytes())
    (ui/'icons.txt').write_text('\n'.join(index)+'\n')
    for texture,name,size in [(917,'sky',512)]:
        im=objects[texture].read().image.convert('RGBA').resize((size,size),Image.Resampling.LANCZOS)
        if name=='sky':im=im.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
        (media/(name+'.rgba')).write_bytes(im.tobytes())
    from flow_material import bake as flow_bake
    flow_bake(data,media,objects)
    print(len(index),'icons,',len(scenarios),'scenario definitions')
    from trophy_art import bake as trophy_bake
    import os
    cache=os.environ.get('CC_TROPHY_ICONS')
    trophy_bake(data,stage,Path(cache) if cache else None)

if __name__=='__main__':bake(Path(sys.argv[1]),Path(sys.argv[2]))
