"""Cook only the original Auto pause game selector for Classic and Cure."""
import struct
import sys
from pathlib import Path
from PIL import Image
import UnityPy
from prefabs import text

PANELS = ((26701, 115810), (33914, 125467))
CROP = 'Drop_Down_Button_Normal_Cure'


def bake(data, dest):
    objects = UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    raw = lambda i: objects[i].get_raw_data()
    ref = lambda buf, off: struct.unpack_from('<q', buf, off)[0]
    owner = lambda i: objects[i].read(check_read=False).m_GameObject.m_PathID
    sprite_atlas = {}

    def visit(i, parent, nodes, keep=0):
        g = objects[i].read()
        cs = [q.component.deref() for q in g.m_Component]
        t = cs[0].read()
        if g.m_Name.startswith(('TooltipDetector', 'CursorAnchor')) or i in (21726,33534):
            return
        widgets = []
        for c in cs[1:]:
            if c.type.name != 'MonoBehaviour':
                continue
            kind = c.read(check_read=False).m_Script.deref().peek_name()
            if kind not in ('UISprite','UILabel'):
                continue
            z = c.get_raw_data()
            if kind == 'UISprite':
                sprite_atlas[text(z,80)[0]] = ref(z,72)
            widgets.append((c.path_id, kind == 'UILabel', z))
        nodes.append((i,parent,g,t,widgets))
        for child in t.m_Children:
            n = child.deref().read().m_GameObject.m_PathID
            if not keep or n == keep:
                visit(n,i,nodes)

    entries = []
    for panel,controller in PANELS:
        row=owner(controller)
        z=raw(controller)
        prev,next_=(ref(z,p) for p in (36,48))
        loc=ref(z,60)
        nodes=[]
        visit(panel,0,nodes,row)
        label=next(cid for i,_,_,_,ws in nodes if i==owner(loc) for cid,k,_ in ws if k)
        links=(row,label,ref(raw(prev),148),ref(raw(next_),148))
        pos=68
        words=[]
        for _ in range(2):
            n,=struct.unpack_from('<i',z,pos)
            pos+=4
            if n!=2:
                raise ValueError('Unexpected original AutoPause selector values')
            for _ in range(n):
                word,pos=text(z,pos)
                words.append(word)
        if words!=['Off','On','Off','On']:
            raise ValueError(f'Unexpected AutoPause selector mapping {words}')
        entries.append((links,words,nodes))

    atlas=raw(sprite_atlas[CROP])
    # The Cure widget points to an empty UIAtlas alias with a replacement PPtr.
    if sprite_atlas[CROP]==85244:
        atlas=raw(ref(atlas,56))
    mat,n=struct.unpack_from('<qi',atlas,36)
    info=objects[mat].read().m_SavedProperties
    p=48
    for _ in range(n):
        name,p=text(atlas,p)
        x,y,w,h,*edges=struct.unpack_from('<12i',atlas,p)
        p+=48
        if name!=CROP:
            continue
        if (w,h)!=(61,47):
            raise ValueError('Unexpected Cure arrow button crop')
        source=dict(info.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image
        tile=source.crop((x,y,x+w,y+h)).convert('RGBA')
        if mat in (219,221,223,224):
            tile=Image.frombytes('RGBa',tile.size,tile.tobytes()).convert('RGBA')
        break
    else:
        raise ValueError('Missing Cure AutoPause arrow crop')

    with dest.open('wb') as f:
        def put(fmt,*v): f.write(struct.pack('<'+fmt,*v))
        def blob(val): put('I',len(val));f.write(val)
        f.write(b'COP1')
        put('10i',w,h,*edges[:8])
        f.write(tile.tobytes())
        for links,words,nodes in entries:
            put('4i',*links)
            for word in words:
                blob(word.encode())
            put('i',len(nodes))
            for i,parent,g,t,widgets in nodes:
                put('ii?',i,parent,g.m_IsActive)
                blob(g.m_Name.encode())
                pos=t.m_LocalPosition
                lift=t.m_Father.deref().read().m_LocalPosition.y if parent==0 else 0
                put('3f',pos.x,pos.y+lift,pos.z)
                for v in (t.m_LocalScale,t.m_LocalRotation):
                    put('3f',v.x,v.y,v.z)
                put('f',t.m_LocalRotation.w)
                put('i',len(widgets))
                for cid,k,z in widgets:
                    put('i?',cid,k);blob(z)
    print(f'Two original AutoPause selectors, one {w} × {h} crop, {dest.stat().st_size} bytes')


if __name__=='__main__':bake(Path(sys.argv[1]),Path(sys.argv[2]))
