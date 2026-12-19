"""Export the playable HUD as NGUI hierarchies. Keep the source widget rectangles,
local transforms, sliced sprite borders, controller links and input colliders.
The historic hud.rgba package path is retained for incremental installs.
"""
import struct,sys
from pathlib import Path
from functools import lru_cache
import UnityPy
from PIL import Image,ImageOps
from prefabs import text

# Actual GameObject path IDs. The two HUDs share some atlas regions but not
# their widgets or their event targets. Instantiate only the active context.
GROUPS=(15135,15115,15118,12755,12756,15912,12718,12738,12730,18627,
        35305,35332,35309,19057,19058,35359,2781,2794)
BIND=('CountryIcon','CountryBorder','HudBarObject','HudTextObject','HudTextObjectCure',
      'CHUDContextSubScreen','CHUDXenolithContextSubScreen','CHUDNecroaSubScreen',
      'CHUDSimianContextSubScreen','CHUDCureContextSubScreen','NewsHistory',
      'NewsHistoryObject','NewsDateObject','TweenScale','TweenAlpha','UIScrollBar',
      'UILabelAutotranslate','UILabelAutoupper','UITexture','UIStretch','NewsItemObject','UIPanel')

def bake(data,dest,portraits=True):
    assets=UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    raw=lambda i:assets[i].get_raw_data()
    ref=lambda b,p:struct.unpack_from('<q',b,p)[0]
    trees={}
    needed={}
    faces=set()
    @lru_cache(None)
    def atlas(index):
        b=raw(index)
        mat,n=struct.unpack_from('<qi',b,36)
        if not n:return atlas(ref(b,56))
        rects={};pos=48
        for _ in range(n):
            key,pos=text(b,pos)
            rects[key]=struct.unpack_from('<12i',b,pos)
            pos+=48
        return mat,rects
    def visit(i,parent,rows):
        go=assets[i].read()
        if go.m_Name.startswith(('Controller','Button_Controller','Glyph_','Highlight_','MP_Highlight','Tooltip','Defcon','Rotary','Alpha_Sprite')):return
        parts=[c.component.deref() for c in go.m_Component]
        t=parts[0].read()
        widgets=[];links=[]
        for c in parts[1:]:
            if c.type.name=='BoxCollider':
                col=c.read();p=col.m_Center;v=col.m_Size
                links.append(('Box',c.path_id,struct.pack('<4f',p.x,p.y,v.x,v.y)))
            if c.type.name!='MonoBehaviour':continue
            kind=c.read(check_read=False).m_Script.deref().peek_name()
            b=c.get_raw_data()
            if kind in BIND:links.append((kind,c.path_id,b))
            if kind not in ('UISprite','UILabel'):continue
            if kind=='UISprite':
                key,end=text(b,80)
                idx=ref(b,72)
                if not idx or not key:continue
                mat,regions=atlas(idx)
                if key not in regions:
                    print('absent',i,key,idx);continue
                needed[key]=(mat,regions[key])
            else:
                value,end=text(b,96);faces.add((ref(b,76),struct.unpack_from('<i',b,end)[0]))
            widgets.append((c.path_id,kind=='UILabel',b))
        rows.append((i,parent,go,t,widgets,links))
        for child in t.m_Children:visit(child.deref().read().m_GameObject.m_PathID,i,rows)
    for i in GROUPS:
        trees[i]=[]
        visit(i,0,trees[i])
    more=set('Arid Humid Cold Hot Rich Poor Urban Rural None Healthy Dead Infected Unknown Bar_Infected_Xenolith magnifying_glass magnifying_glass_0 Necroa_Small News_Bar_Realistic News_Bar_Normal News_Bar_Medium News_Bar_Important CureBeaker_Cure_Bar CureBeaker_Cure_Bar_Fill'.split())
    for idx in (85183,85204,85266,110774,115090,123446,85211):
        mat,regions=atlas(idx)
        for key in sorted(more):
            if key in regions:needed.setdefault(key,(mat,regions[key]))
    print('faces',sorted(faces),'missing dynamic',sorted(more-needed.keys()))
    @lru_cache(None)
    def texture(material):
        props=assets[material].read().m_SavedProperties
        return dict(props.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image.convert('RGBA')
    tiles={}
    for key,(mat,region) in needed.items():
        x,y,w,h,*edges=region
        tile=texture(mat).crop((x,y,x+w,y+h))
        # One premultiplied sheet. Keep padding and all four nine-slice borders.
        if mat not in (219,221,223,224):
            tile=Image.frombytes('RGBA',tile.size,tile.convert('RGBa').tobytes())
        tiles[key]=(tile,edges)
    print('materials',sorted(set(a for a,r in needed.values())),'big',sorted(((tile.width*tile.height,k,tile.size) for k,(tile,e) in tiles.items()),reverse=True)[:11])
    # Duplicating the outer pixel prevents filtering into a neighbouring sprite.
    tops=[1]*1024;packed=[]
    for key,(tile,edges) in sorted(tiles.items(),key=lambda x:(-x[1][0].height,-x[1][0].width,x[0])):
        w,h=tile.size
        y,x=min((max(tops[x-1:x+w+1]),x) for x in range(1,1024-w))
        tops[x-1:x+w+1]=[y+h+2]*(w+2)
        packed.append((key,x,y,w,h,edges))
    height=(max(tops)+3)&~3
    print('HUD',len(trees),'trees',sum(map(len,trees.values())),'nodes',len(packed),'regions','height',height)
    if height>2048:raise ValueError('HUD atlas too large')
    page=Image.new('RGBA',(1024,height))
    for key,x,y,w,h,_ in packed:
        tile=tiles[key][0];page.paste(tile,(x,y))
        for a,b in ((0,-1),(w-1,w)):page.paste(tile.crop((a,0,a+1,h)),(x+b,y))
        for a,b in ((0,-1),(h-1,h)):page.paste(page.crop((x-1,y+a,x+w+1,y+a+1)),(x-1,y+b))
    with dest.open('wb') as f:
        def put(fmt,*v):f.write(struct.pack('<'+fmt,*v))
        def blob(val):put('I',len(val));f.write(val)
        f.write(b'HNG1')
        put('ii',*page.size);f.write(page.tobytes());put('i',len(packed))
        for key,x,y,w,h,edges in packed:blob(key.encode());put('12i',x,y,w,h,*edges)
        put('i',len(trees))
        for key,nodes in trees.items():
            put('ii',key,len(nodes))
            for i,parent,go,t,widgets,links in nodes:
                put('ii?',i,parent,go.m_IsActive);blob(go.m_Name.encode())
                for v in [t.m_LocalPosition,t.m_LocalScale,t.m_LocalRotation]:put('3f',v.x,v.y,v.z)
                put('f',t.m_LocalRotation.w);put('i',len(widgets))
                for cid,label,z in widgets:put('i?',cid,label);blob(z)
                put('i',len(links))
                for kind,cid,b in links:blob(kind.encode());put('i',cid);blob(b)
    if not portraits:return
    names = (dest.parents[2]/'countries.txt').read_text().splitlines()
    textures = {r.peek_name().lower().replace('_',''):r for r in assets.values() if r.type.name=='Texture2D'}
    # World has no country selected: the original CountryStateCamera
    # default definition references the Western state-zero texture.
    dest_world=dest.parent.parent/'media/world-portrait.rgba'
    dest_world.parent.mkdir(exist_ok=True,parents=True)
    world=ImageOps.fit(textures['countrystatewestern1-2'].read().image.convert('RGB'),
                       (80,80),Image.Resampling.LANCZOS)
    dest_world.write_bytes(world.convert('RGBA').tobytes())
    # Fixed-length records let the Vita read only the selected portrait.
    for level,suffix in enumerate(('1-2','3','4-5','6-7')):
        portraits = bytearray()
        for i,name in enumerate(names):
            key = ('CountryState_'+name+'_'+suffix).lower().replace('_','')
            tile = ImageOps.fit(textures[key].read().image.convert('RGB'),(80,80),Image.Resampling.LANCZOS)
            portraits.extend(tile.convert('RGBA').tobytes())
        (dest.parent/f'country-hud-{level}.rgba').write_bytes(portraits)
if __name__=='__main__':bake(Path(sys.argv[1]),Path(sys.argv[2]),'--widgets-only' not in sys.argv)
