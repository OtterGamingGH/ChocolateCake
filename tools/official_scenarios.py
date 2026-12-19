"""Cook the original Official Scenario row and detail prefabs from owned local data."""
import gzip
import struct
import sys
from pathlib import Path
from PIL import Image
import UnityPy
from prefabs import text


ICON_SIDE = 184


def bake(data, stage, dest):
    objects = UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    raw = lambda i: objects[i].get_raw_data()
    ref = lambda buf, off: struct.unpack_from('<q', buf, off)[0]
    owner = lambda i: objects[i].read(check_read=False).m_GameObject.m_PathID
    screen = raw(127459)
    row_controller = ref(screen, 200)
    row_raw = raw(row_controller)
    detail = owner(ref(screen, 80))
    detail = objects[detail].read().m_Component[0].component.deref().read().m_Father.deref().read()
    detail = detail.m_Father.deref().read().m_GameObject.m_PathID
    assert detail == 27310
    untab = owner(ref(screen, 224))
    clip = raw(ref(screen, 68))
    description_clip = raw(101505)
    scroll = raw(ref(screen, 188))
    fill_obj = objects[owner(ref(raw(ref(screen,152)), 36))].read()
    fill, = (c.component.path_id for c in fill_obj.m_Component
             if c.component.deref().type.name=='MonoBehaviour')
    assert fill == 99853
    row_ids = [ref(row_raw, p) for p in (40,52,64,76,88,112,124,148)]
    pres_ids = [ref(screen, 80), ref(screen, 92), ref(screen, 104), owner(ref(screen, 116)),
                owner(ref(screen, 128)), untab, owner(ref(screen, 68)), owner(101505), owner(ref(screen,188)),
                owner(ref(screen,152)), ref(screen,164)]
    sprite_sources = {}
    external_icons = {108425,85428}
    banned = ('Glyph', 'Controller_Glyph', 'CursorAnchor', 'ScrollWheel_Detector')

    def visit(i, parent, out):
        go = objects[i].read()
        if go.m_Name.startswith(banned):
            return
        cs = [q.component.deref() for q in go.m_Component]
        t = cs[0].read()
        widgets = []
        for c in cs[1:]:
            if c.type.name != 'MonoBehaviour':
                continue
            kind = c.read(check_read=False).m_Script.deref().peek_name()
            if kind not in ('UISprite','UILabel'):
                continue
            z = c.get_raw_data()
            if kind=='UISprite' and c.path_id not in external_icons:
                n,_ = text(z,80)
                sprite_sources[n] = ref(z,72)
            widgets.append((c.path_id,kind=='UILabel',z))
        out.append((i,parent,go,t,widgets))
        for child in t.m_Children:
            visit(child.deref().read().m_GameObject.m_PathID,i,out)

    trees = []
    for i in (owner(row_controller), detail, 9320, owner(ref(screen,68))):
        nodes = []
        visit(i,0,nodes)
        trees.append(nodes)
    # The existing original archives already contain ordinary controls and
    # typography; only store the dedicated row and detail regions missing there.
    needed = ('Scenario_Background','Scenario_Checkmark','Scenario_Frame','Locked_Small',
              'Rating_Empty','Progress_Bar_Unlock','Bar_Frame','Dec_BarStart')
    metadata = {}
    with (stage/'texts.bin').open('rb') as text_archive:
        for line in (stage/'texts.tsv').read_text().splitlines()[1:]:
            key, _, _, offset, length = line.split('\t')
            if not (key.startswith('OfficialScenarios/') and key.endswith('/scenario.txt')):
                continue
            text_archive.seek(int(offset))
            body=text_archive.read(int(length)).decode('utf-8-sig','replace')
            fields={a.strip():b.strip() for a,b in (s.split(':',1) for s in body.splitlines() if ':' in s)}
            sid=key.split('/')[1][:-9]
            if sid=='cure' or sid.startswith('cure_'):
                continue
            try: date=int(fields.get('scen_created_date',''))
            except ValueError: date=0
            if not -2147483648<=date<=2147483647:date=0
            metadata[sid]=(fields['scen_icon'],date)
    sources={name:sprite_sources[name] for name in needed}
    sources.update((name,85266) for name,_ in metadata.values())
    for name in ('Rating_Copper','Rating_Silver','Rating_Gold','Rating_Mega'):
        sources[name]=85183
    def resolve(a):
        if struct.unpack_from('<i',raw(a),44)[0]==0:
            return resolve(ref(raw(a),56))
        return a
    sources={name:resolve(a) for name,a in sources.items()}
    tiles={}
    for atlas in sorted(set(sources.values())):
        z=raw(atlas)
        mat,count=struct.unpack_from('<qi',z,36)
        prop=objects[mat].read().m_SavedProperties
        image=dict(prop.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image.convert('RGBA')
        at=48
        for _ in range(count):
            name,at=text(z,at)
            x,y,w,h,*edges=struct.unpack_from('<12i',z,at); at+=48
            if sources.get(name)!=atlas:
                continue
            tile=image.crop((x,y,x+w,y+h))
            # Portraits retain the actual source premultiplication. Ordinary
            # mixed-atlas widgets use the shared renderer's straight-alpha sheet.
            if atlas==85266 and name in {icon for icon,_ in metadata.values()}:
                if mat!=219 or (w,h)!=(ICON_SIDE,ICON_SIDE):
                    raise ValueError(f'Unexpected official portrait format {name}')
                tiles[name]=tile,edges
            else:
                if mat in (219,221,223,224):
                    tile=Image.frombytes("RGBa",tile.size,tile.tobytes()).convert("RGBA")
                tiles[name]=tile,edges
    if missing:=set(sources)-set(tiles):
        raise ValueError(f'Missing original official scenario art: {sorted(missing)}')
    static=Image.new('RGBA',(1024,256))
    static_names=[key for key,source in sources.items() if source!=85266 or key in needed]
    packed=[]
    tops=[1]*1024
    for name in sorted(static_names,key=lambda n:(-tiles[n][0].height,-tiles[n][0].width,n)):
        tile,edges=tiles[name]; w,h=tile.size
        y,x=min((max(tops[u:u+w+2]),u) for u in range(1,1024-w-1))
        if y+h>=static.height:raise ValueError('official style sheet overflow')
        static.paste(tile,(x,y));tops[x:x+w+2]=[y+h+2]*(w+2)
        packed.append((name,x,y,w,h,*edges))
    with dest.open('wb') as f:
        def put(fmt,*v):f.write(struct.pack('<'+fmt,*v))
        def blob(val):put('I',len(val));f.write(val)
        f.write(b'COS1')
        put('8i',*row_ids)
        put('11i',*pres_ids)
        for buf, offsets in ((clip,(124,132,140)),(description_clip,(124,132,140)),(raw(92318),(60,))):
            put('f'*len(offsets),*(struct.unpack_from('<f',buf,p)[0] for p in offsets))
        put('3i',ref(scroll,40),ref(scroll,52),fill)
        put('2i',*static.size);f.write(static.tobytes())
        put('i',len(packed))
        for name,*bounds in packed:blob(name.encode());put('12i',*bounds)
        for nodes in trees:
            put('i',len(nodes))
            for i,parent,go,t,widgets in nodes:
                put('ii?',i,parent,go.m_IsActive);blob(go.m_Name.encode())
                for v in (t.m_LocalPosition,t.m_LocalScale,t.m_LocalRotation):put('3f',v.x,v.y,v.z)
                put('f',t.m_LocalRotation.w);put('i',len(widgets))
                for cid,label,z in widgets:put('i?',cid,label);blob(z)
        put('i',len(metadata))
        for sid,(name,date) in sorted(metadata.items()):
            tile,edges=tiles[name]
            blob(sid.encode());blob(name.encode());put('i',date);put('8i',*edges)
            blob(gzip.compress(tile.tobytes(),mtime=0))
    print(f'Original Official Scenario row/details/progress, {len(metadata)} portraits, {dest.stat().st_size} bytes')


if __name__=='__main__':
    bake(*(Path(arg) for arg in sys.argv[1:]))
