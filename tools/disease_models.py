"""Pack the front-layer preview meshes from the supplied Unity build."""
from pathlib import Path
import struct,sys,math
import UnityPy
from PIL import Image,ImageChops
from UnityPy.helpers.MeshHelper import MeshHandler
def bake(data,out):
    assets=UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    # Match the DiseaseCamera/Layer_Front renderers in level0, including FrozenVirus.
    ids=[1054,1261,1517,1057,1049,1270,1290,1491,1489,1044,1043,1024,1528]
    normals=[540,581,969,371,782,406,686,727,396,935,551,900,844]
    for slot,i in enumerate(ids):
        mesh=MeshHandler(assets[i].read());mesh.process()
        verts=mesh.m_Vertices
        faces=[tri for sub in mesh.get_triangles() for tri in sub]
        assert len(verts)==len(mesh.m_Normals)<16384 and 0<len(faces)<32000
        center=[(max(v)+min(v))/2 for v in zip(*verts)]
        radius=max(math.dist(p,center) for p in verts)
        print(slot,assets[i].peek_name(),len(faces),[round((max(a)-min(a))/radius,2) for a in zip(*verts)])
        with (out/('preview%d.bin'%slot)).open('wb') as f:
            f.write(struct.pack('<II',len(verts),len(faces)*3))
            assert len(mesh.m_Tangents)==len(verts)
            for p,n,uv,t in zip(verts,mesh.m_Normals,mesh.m_UV0,mesh.m_Tangents):
                f.write(struct.pack('<12f',*((a-b)/radius for a,b in zip(p,center)),*n,uv[0],1-uv[1],*t))
            for tri in faces:f.write(struct.pack('<3H',*tri))
            # DXT5nm stores tangent X in alpha and Y in green. Bake a fixed
            # grazing light into the texture for the Vita fixed-function path.
            normal=assets[normals[slot]].read().image.convert("RGBA").resize((512,512))
            # UnpackNormalmapRGorAG. X is red on the crystal DXT1 map
            # and alpha on the DXT5nm sheets with a white red channel.
            a=ImageChops.multiply(normal.getchannel("R"),normal.getchannel("A"))
            g=normal.getchannel("G")
            shade=Image.new("L",normal.size)
            shade.putdata([max(54,min(255,201+int((x-128)*.92-(y-128)*1.24))) for x,y in zip(a.getdata(),g.getdata())])
            f.write(shade.tobytes())
            # Retain tangent normals, with the original crystal and ice detail in B.
            detail=Image.new("L",normal.size,128)
            if slot in (11,12):
                detail=assets[622 if slot==11 else 938].read().image.convert("L").resize(normal.size)
            f.write(Image.merge("RGB",(a,g,detail)).tobytes())
            mat=assets[[168,176,172,174,175,173,167,169,178,187,186,206,170][slot]].read().m_SavedProperties
            col=dict(mat.m_Colors);params=dict(mat.m_Floats)
            for key in ["_Color","_Emission","_RimColor"]:
                c=col[key if slot!=11 or key!="_RimColor" else "_ReflectColor"]
                f.write(struct.pack("<3f",c.r,c.g,c.b))
            f.write(struct.pack("<f",params.get("_RimPower",1.321)))
            spec=col.get("_SpecColor")
            rgb=(spec.r,spec.g,spec.b) if spec else (.5,.5,.5)
            f.write(struct.pack("<4f",*rgb,128*params.get("_Shininess",.078125)))
    scope(assets,out)

def scope(assets,out):
    """Static pass of GameSetupScreen/PlagueSummaryPanel/Anchor-Center."""
    import numpy as np
    from prefabs import text
    def sheet(id,wanted):
        raw=assets[id].get_raw_data()
        mat,n=struct.unpack_from('<qi',raw,36)
        image=dict(assets[mat].read().m_SavedProperties.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image.convert('RGBA')
        regions={};at=48
        for _ in range(n):
            key,at=text(raw,at);x,y,w,h=struct.unpack_from('<4i',raw,at);at+=48
            if key in wanted:
                tile=image.crop((x,y,x+w,y+h))
                if mat==213:tile=Image.frombytes("RGBa",tile.size,tile.tobytes()).convert('RGBA')
                regions[key]=tile
        return regions
    def tr(go):return assets[go].read().m_Component[0].component.deref().read()
    def rgba(im):return np.array(im,dtype=np.float32)/255
    def image(a):return Image.fromarray(np.rint(np.clip(a,0,1)*255).astype('uint8'))
    def blend(back,front):
        return back*(1-front[:,:,3:])+front[:,:,:3]*front[:,:,3:]
    # Use the actual background atlas and the two premultiplied vignette layers.
    bg=sheet(85211,['Red_Bg_01','Blue_Bg_01_Cure','Vignette_Disease_1250','Vignette_Disease_1250_Cure'])
    overlay=sheet(85204,['circle_outer','Center_Spinner','Inner_Circle_Trim','Side_Scanner','Microscope_Line_01','Circle_Out_Centre_01','Circle_Out_Centre_02'])
    scale=tr(7395).m_LocalScale.x*.5
    for k,i in enumerate([416,817]):
        lens=assets[i].read().image.convert('RGB')
        plane=rgba(bg['Blue_Bg_01_Cure' if k else 'Red_Bg_01'].resize((960,544)))[:,:,:3]
        # RenderTexture_Disease has a separate additive lighting pass. Bake its
        # low-frequency component once. The normal-mapped mesh remains live.
        yy,xx=np.mgrid[-272:272,-480:480]
        r=np.hypot(xx,yy)
        a=rgba(lens.resize((544,544)))
        center=np.zeros_like(plane)
        center[:,208:752]=np.clip((a-.16)*1.6,0,1)**1.55
        strength=np.clip((260-r)/83,0,1)[:,:,None]*center
        light=np.array([.59,.85,.93] if k else [.97,.66,.68],dtype=np.float32)
        plane=plane*(.43+.32*np.clip((380-r)/180,0,1)[:,:,None])
        plane=plane*(1-strength)+light*strength
        for j,c in [(7963,91392),(7967,91457)]:
            data=assets[c].get_raw_data()
            v=tr(j)
            size=round(struct.unpack_from('<i',data,52)[0]*v.m_LocalScale.x*.5)
            layer=Image.new('RGBA',(960,544))
            tile=bg['Vignette_Disease_1250'+('_Cure' if k else '')].resize((size,size),Image.Resampling.LANCZOS)
            layer.paste(tile,(480-size//2,272-round(v.m_LocalPosition.y*.5)-size//2))
            plane=blend(plane,rgba(layer)*np.array(struct.unpack_from('<4f',data,32),dtype=np.float32))
        # Restore the original microscope children with their signed scale,
        # pivot, rotation and serialized alpha. These sprites use Atlas_Overlay.
        for parent in (7404,7428):
            for item in tr(parent).m_Children:
                transform=item.deref().read()
                go=transform.m_GameObject.deref().read()
                if not go.m_IsActive:continue
                raw=go.m_Component[1].component.deref().get_raw_data()
                key,_=text(raw,80)
                if key not in overlay:continue
                pivot,w,h,_=struct.unpack_from('<4i',raw,48)
                pos=transform.m_LocalPosition;s=transform.m_LocalScale;q=transform.m_LocalRotation
                angle=math.atan2(q.z,q.w)*2
                cx=(1-pivot%3)*w*.5*s.x
                cy=(pivot//3-1)*h*.5*s.y
                x=480+scale*(pos.x+math.cos(angle)*cx-math.sin(angle)*cy)
                y=272-scale*(pos.y+math.sin(angle)*cx+math.cos(angle)*cy)
                tile=overlay[key].resize((round(w*abs(s.x)*scale),round(h*abs(s.y)*scale)),Image.Resampling.LANCZOS)
                if s.x<0:tile=tile.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
                if s.y<0:tile=tile.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
                if angle:tile=tile.rotate(math.degrees(angle),expand=True,resample=Image.Resampling.BICUBIC)
                layer=Image.new('RGBA',(960,544))
                layer.paste(tile,(round(x-tile.width*.5),round(y-tile.height*.5)))
                f=rgba(layer)*np.array(struct.unpack_from('<4f',raw,32),dtype=np.float32)
                # Overlay blend in display space, restricted to sprite coverage.
                f[:,:,:3]=np.where(plane<.5,2*plane*f[:,:,:3],1-2*(1-plane)*(1-f[:,:,:3]))
                plane=blend(plane,f)
        (out/('scope%d.rgba'%k)).write_bytes(image(plane).convert('RGBA').tobytes())
        (out/('lens%d.rgba'%k)).write_bytes(assets[i].read().image.convert('RGBA').tobytes())
if __name__=='__main__':bake(Path(sys.argv[1]),Path(sys.argv[2]))
