"""Bake the PC water inputs onto the original subdivided sea mesh and pack four particle textures."""
import gzip, struct, os, sys
from pathlib import Path
import numpy as np
from PIL import Image
import UnityPy

def water_mesh(file):
    with gzip.open(file) as src:
        magic,n,m=struct.unpack('<4sII',src.read(12))
        if magic!=b'CCM1' or m<2:raise ValueError('world mesh')
        for _ in range(n):
            w,h=struct.unpack('<II',src.read(8))
            src.seek(w*h*4,os.SEEK_CUR)
        for _ in range(2):
            tex,country,count=struct.unpack('<III',src.read(12))
            v=np.frombuffer(src.read(count*20),'<f4').reshape(-1,3,5)
    # Share the original plane's projection and UV seams. Four subdivisions
    # per edge leave 640 triangles for the two moving texture coordinates.
    def pt(i,j):return [(4-i-j)/4,i/4,j/4]
    weights=[]
    for i in range(4):
        for j in range(4-i):
            weights.extend((pt(i,j),pt(i+1,j),pt(i,j+1)))
            if i+j<3:weights.extend((pt(i+1,j),pt(i+1,j+1),pt(i,j+1)))
    return (np.asarray(weights)@v).reshape(-1,5)

def bake(data,media,objects):
    def material(n):return objects[n].read().m_SavedProperties
    def pixels(ref):return ref.m_Texture.deref().read().image.convert('RGBA')
    atlas=Image.new('RGBA',(256,256))
    for k in range(4):
        m=material(12+k)
        img=pixels(dict(m.m_TexEnvs)['_MainTex'])
        color=dict(m.m_Colors)['_TintColor']
        if img.size!=(128,128):raise ValueError('cloud particle dimensions')
        a=np.array(img,dtype=float)*[color.r,color.g,color.b,2*color.a]
        atlas.paste(Image.fromarray(a.clip(0,255).round().astype('uint8')),((k&1)*128,(k>>1)*128))
    (media/'cloud.rgba').write_bytes(atlas.tobytes())
    env=UnityPy.load(str(data/'level0'))
    ob=next(o.read() for o in env.objects if o.type.name=='GameObject' and o.peek_name()=='world_planeSea_Flow')
    raw=next(x.component.deref().get_raw_data() for x in ob.m_Component if x.component.m_PathID==48506)
    speed,length,mode=struct.unpack_from('<ffi',raw,36)
    if not (0<speed<10 and 0<length<20 and mode==0):raise ValueError('Unexpected flow parameters')
    m=material(11)
    slots,scalars,colors=map(dict,[m.m_TexEnvs,m.m_Floats,m.m_Colors])
    diffuse=slots['_FlowTexture']
    bump=slots['_FlowBump']
    if (diffuse.m_Scale.x,diffuse.m_Scale.y)!=(2*bump.m_Scale.x,2*bump.m_Scale.y):
        raise ValueError('Unexpected water tiling')
    def resized(slot,n):
        return np.asarray(pixels(slot).transpose(Image.Transpose.FLIP_TOP_BOTTOM).resize((n,n),Image.Resampling.LANCZOS),dtype=float)
    # The normal map repeats once per two albedo tiles. Approximate the
    # static highlight offline with Unity's packed alpha/green normals.
    normal=resized(bump,512)[:,:,[3,1]]/127.5-1
    nx,ny=normal[:,:,0],normal[:,:,1]
    nz=np.sqrt(np.clip(1-nx*nx-ny*ny,0,1))
    spec=np.clip(.22*nx+.25*ny+.94*nz,0,1)**(1+128*scalars['_Shininess'])
    albedo=np.tile(resized(diffuse,256),(2,2,1))
    tint=colors['_FlowColor']
    albedo[:,:,:3]*=np.array([tint.r,tint.g,tint.b])*scalars['_Emission']
    albedo[:,:,:3]+=((spec-spec.mean())*scalars['_Strength']*86)[:,:,None]
    (media/'ocean.rgba').write_bytes(albedo.round().clip(0,255).astype('uint8').tobytes())
    v=water_mesh(media/'world.gz')
    uv=v[:,3:5]/[diffuse.m_Scale.x,diffuse.m_Scale.y]
    def sample(slot):
        im=np.asarray(pixels(slot))
        pos=((uv*[slot.m_Scale.x,slot.m_Scale.y]+[slot.m_Offset.x,slot.m_Offset.y])%1)
        return im[-1-(pos[:,1]*im.shape[0]).astype(int),(pos[:,0]*im.shape[1]).astype(int)]/255.
    flow=sample(slots['_FlowMap'])
    noise=sample(slots['_Noise'])[:,0]
    # The fixed-function path interpolates per-vertex flow instead of doing
    # a dependent texture read per fragment. Keep a single continuous seam.
    v[:,3:5]*=.5
    velocity=(flow[:,:2]*2-1)*(.5*scalars['_Strength'])
    v[:,3:5]+=velocity*(noise[:,None]-.5)
    out=np.column_stack((v,velocity)).astype('<f4')
    if len(out)>4096 or not np.isfinite(out).all():raise ValueError('invalid flow mesh')
    with (media/'flow.bin').open('wb') as f:
        f.write(struct.pack('<4sffIf',b'FL01',speed,length,len(out),tint.a))
        f.write(out.tobytes())
    print('world_planeSea_Flow',speed,length,len(out),'vertices, four cloud materials')

if __name__=='__main__':
    data=Path(sys.argv[1])
    bake(data,Path(sys.argv[2]),UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects)
