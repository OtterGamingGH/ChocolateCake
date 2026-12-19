"""Bake the Evolved map prefab projections and streamed Unity animation tracks."""
import struct
import zlib
from functools import lru_cache
import numpy as np
from PIL import Image
from UnityPy.helpers.MeshHelper import MeshHandler

# Serialized BonusObject PPtrs in the level0 CInterfaceManager. The order
# matches its managed fields. Keep these slots in sync with BubbleView.cs.
OFFSETS=(*range(36,324,12),*range(468,528,12))
SIZE=128

def unit(v):
    return v/np.maximum(np.linalg.norm(v,axis=-1,keepdims=True),1e-8)

def sample(pixels,uv):
    h,w=pixels.shape[:2]
    x,y=np.moveaxis((uv*[w,-h]+[-.5,h-.5]).clip(0,[w-1.001,h-1.001]),-1,0)
    i,j=x.astype(int),y.astype(int)
    a,b=(x-i)[...,None],(y-j)[...,None]
    return (pixels[j,i]*(1-a)+pixels[j,i+1]*a)*(1-b)+(pixels[j+1,i]*(1-a)+pixels[j+1,i+1]*a)*b

def raster(reader,part):
    """Orthographic front projection, depth-tested per triangle at 2x."""
    m=MeshHandler(reader.read());m.process()
    pos,norm,uv=(np.asarray(a,float) for a in (m.m_Vertices,m.m_Normals,m.m_UV0))
    if part=='Pin':
        pos=pos[:,[0,2,1]];norm=norm[:,[0,2,1]]
        pos[:,2]*=-1;norm[:,2]*=-1
    elif part=='Icon':
        # The root rotation maps local +Y down. The icon is front-facing,
        # whereas the projected pin and ground plane are already oriented.
        pos[:,1]=-(pos[:,1]+.0204211324)
        norm[:,1]*=-1
    size=1.65 if part=='Shadow' else 1.075
    v=pos[:,:2]*[SIZE/size,-SIZE/size]+(SIZE-1)/2
    buf=np.zeros((SIZE,SIZE,6));buf[:,:,0]=-1000
    attr=np.column_stack([pos[:,2],norm,uv])
    for tri in m.get_triangles()[0]:
        points=v[list(tri)]
        x0,y0=np.maximum(0,np.ceil(points.min(0)).astype(int))
        x1,y1=np.minimum(SIZE-1,np.floor(points.max(0)).astype(int))
        if x1<x0 or y1<y0:continue
        (ax,ay),(bx,by),(cx,cy)=points
        det=(by-cy)*(ax-cx)+(cx-bx)*(ay-cy)
        if abs(det)<1e-8:continue
        y,x=np.mgrid[y0:y1+1,x0:x1+1]
        a=((by-cy)*(x-cx)+(cx-bx)*(y-cy))/det
        b=((cy-ay)*(x-cx)+(ax-cx)*(y-cy))/det
        c=1-a-b
        result=np.stack((a,b,c),-1)@attr[list(tri)]
        old=buf[y0:y1+1,x0:x1+1]
        mask=(np.minimum(np.minimum(a,b),c)>=-1e-7)&(old[:,:,0]<result[:,:,0])
        old[mask]=result[mask]
    return buf[:,:,0]>-999,unit(buf[:,:,1:4]),buf[:,:,4:]

def reflection(cube,n):
    r=2*n*n[...,2:3]-[0,0,1]
    x,y,z=np.moveaxis(r/np.maximum(np.abs(r).max(-1,keepdims=True),1e-8),-1,0)
    face=np.abs(r).argmax(-1)*2+(r.max(-1)<-r.min(-1))
    out=np.zeros_like(n)
    for i,(u,v) in enumerate(((-z,-y),(z,-y),(x,z),(x,-z),(x,-y),(-x,-y))):
        mask=face==i
        out[mask]=sample(cube[i],np.column_stack((u[mask],-v[mask]))*.5+.5)
    return out

def curves(clip,frames):
    c=clip.m_MuscleClip.m_Clip.data.m_StreamedClip
    raw=struct.pack('<%dI'%len(c.data),*c.data);offset=0
    tracks=[[] for _ in range(c.curveCount)]
    while offset<len(raw):
        t,count=struct.unpack_from('<fi',raw,offset);offset+=8
        for _ in range(count):
            index,*coeff=struct.unpack_from('<I4f',raw,offset);offset+=20
            if t>=0:tracks[index].append((t,coeff))
    def evaluate(index,time):
        start,(a,b,c,d)=next(k for k in reversed(tracks[index]) if k[0]<=time+1e-7)
        dt=max(0,time-start)
        return ((a*dt+b)*dt+c)*dt+d
    def track(name,attr,axis=0):
        index=0
        for k in clip.m_ClipBindingConstant.genericBindings:
            if k.attribute==attr and k.path==zlib.crc32(name.encode()):return index+axis
            index+=3 if k.attribute in (1,3) else 1
        return None
    ids=[track('Bubble',1,2),track('Bubble',3),track('Pin',1,2),track('Pin',3),track('Shadow',3)]
    for i in range(frames):
        yield tuple(evaluate(k,i/60.) if k is not None else fallback for k,fallback in zip(ids,(1.436,1,.61,1,1)))

def bake(data,objects,level,dest):
    manager=level[48327].get_raw_data()
    def prefab(at):
        fileid,component=struct.unpack_from('<iq',manager,at-4)
        assert fileid and objects[component].type.name=='MonoBehaviour'
        return struct.unpack_from('<q',objects[component].get_raw_data(),4)[0]
    ids=[prefab(at) for at in OFFSETS]
    assert len(ids)==29 and ids[:3]==[2769,2724,3089]
    stream=objects[2418].read().m_StreamData
    with (data/stream.path).open('rb') as f:
        f.seek(stream.offset)
        cube=np.frombuffer(f.read(stream.size),np.uint8).reshape(6,16,16,4)[:,:,:,1:4]/255.
    @lru_cache(None)
    def mesh(index,part):
        return raster(objects[index],part)
    @lru_cache(None)
    def texture(index):
        return np.array(objects[index].read().image.convert('RGBA'))/255.
    @lru_cache(None)
    def paint(part,mid,matid):
        visible,n,uv=mesh(mid,part)
        mat=objects[matid].read()
        props=mat.m_SavedProperties
        colors={k:np.array([v.r,v.g,v.b,v.a]) for k,v in props.m_Colors}
        textures=dict(props.m_TexEnvs)
        tex=textures['_MainTex']
        value=sample(texture(tex.m_Texture.m_PathID),uv*[tex.m_Scale.x,tex.m_Scale.y]+[tex.m_Offset.x,tex.m_Offset.y])
        shader=mat.m_Shader.m_PathID
        base=colors.get('_Color',np.ones(4))
        if shader in (1546,1548):
            light=unit(np.array([.63,.43,.65]))
            diffuse=np.maximum(n@light,0)[...,None]
            rgb=base[:3]*value[:,:,:3]*(.55+1.85*diffuse)
            if shader==1546:
                power=128*dict(props.m_Floats)['_Shininess']
                gloss=np.maximum(n@unit(light+[0,0,1]),0)[...,None]**power
                rgb+=gloss*colors['_SpecColor'][:3]*value[:,:,3:]*1.3
            if '_Cube' in textures:
                rgb+=reflection(cube,n)*colors['_ReflectColor'][:3]*value[:,:,3:]
            value[:,:,:3]=rgb;value[:,:,3]=1
        elif shader in (1549,1557):value*=base
        elif shader!=1564:print("extra material",part,mat.m_Name,shader)
        value[:,:,3]*=visible
        return Image.fromarray(np.uint8(value.clip(0,1)*255+.5))
    def components(key,result):
        ob=objects[key].read();name=ob.m_Name
        fields={ptr.component.deref().type.name:ptr.component.deref() for ptr in ob.m_Component}
        if 'MeshFilter' in fields and name in ('Bubble','Icon','Bubble_Ring','Pin','Shadow'):
            result[name]=(fields['MeshFilter'].read().m_Mesh.m_PathID,fields['MeshRenderer'].read().m_Materials[0].m_PathID)
        for t in fields['Transform'].read().m_Children:
            components(t.deref().read().m_GameObject.m_PathID,result)
    atlas=Image.new('RGBA',(512,256))
    def place(slot,im):
        atlas.paste(im.resize((64,64),Image.Resampling.LANCZOS),(slot%8*64,slot//8*64))
    for slot,key in enumerate(ids):
        parts={};components(key,parts)
        combined=Image.new('RGBA',(SIZE,SIZE))
        for name in ('Bubble','Bubble_Ring','Icon'):
            combined.alpha_composite(paint(name,*parts[name]))
        place(slot,combined)
        if slot in (1,20):place(29+(slot==20),paint('Pin',*parts['Pin']))
        if slot==1:place(31,paint('Shadow',*parts['Shadow']))
        print(slot,objects[key].read().m_Name,parts['Bubble'],parts['Icon'])
    import spread
    spread.bake(objects,ids,dest.with_name('spread.bin'))
    with dest.open('wb') as out:
        out.write(b'CCB2')
        for k,count in ((2204,31),(2198,19),(2199,121),(2202,31)):
            frames=np.array(list(curves(objects[k].read(),count)),dtype='<f4')
            assert np.isfinite(frames).all() and np.abs(frames).max()<4
            out.write(frames.tobytes())
        out.write(atlas.tobytes())
