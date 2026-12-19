"""Rasterize level0's low-poly country meshes to a lossless country-ID buffer."""
import sys
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

def matrix(t):
    x,y,z,w=(getattr(t.m_LocalRotation,k) for k in 'xyzw')
    r=np.array([[1-2*(y*y+z*z),2*(x*y-w*z),2*(x*z+w*y)],
                [2*(x*y+w*z),1-2*(x*x+z*z),2*(y*z-w*x)],
                [2*(x*z-w*y),2*(y*z+w*x),1-2*(x*x+y*y)]])
    m=np.eye(4)
    m[:3,:3]=r @ np.diag([getattr(t.m_LocalScale,k) for k in 'xyz'])
    m[:3,3]=[getattr(t.m_LocalPosition,k) for k in 'xyz']
    return m

def bake(data,out):
    env=UnityPy.load(str(data/'level0'))
    root=next(o.read() for o in env.objects if o.type.name=='GameObject' and o.peek_name()=='LowPolyCountries')
    shapes=[]
    def traverse(tr, parent, country):
        t=tr.read(); world=parent @ matrix(t); g=t.m_GameObject.deref().read()
        for comp in g.m_Component:
            o=comp.component.deref()
            if o.type.name=='MeshFilter':
                mesh=MeshHandler(o.read().m_Mesh.deref().read());mesh.process()
                v=np.array(mesh.m_Vertices)
                xy=(v[:,:3] @ world[:3,:3].T+world[:3,3])[:,:2]
                for group in mesh.get_triangles():
                    for tri in group: shapes.append((country,xy[list(tri)]))
        for child in t.m_Children:traverse(child.deref(),world,country)
    t=root.m_Component[0].component.deref().read()
    transform=matrix(t)
    p=t.m_Father
    while p.m_PathID:
        parent=p.deref().read();transform=matrix(parent) @ transform;p=parent.m_Father
    names=[]
    for child in t.m_Children:
        g=child.deref().read().m_GameObject.deref().read()
        names.append(g.m_Name)
        traverse(child.deref(),transform,len(names))
    points=np.concatenate([v for _,v in shapes])
    lo,hi=points.min(axis=0),points.max(axis=0)
    width,height=920,365
    scale=min((width-2)/(hi[0]-lo[0]),(height-2)/(hi[1]-lo[1]))
    offset=np.array([width/2,height/2]); center=(lo+hi)/2
    im=Image.new('L',(width,height))
    draw=ImageDraw.Draw(im)
    for idx,coords in shapes:
        xy=(coords-center)*[scale,-scale]+offset
        draw.polygon([tuple(p) for p in xy],fill=idx)
    assert set(im.tobytes())==set(range(len(names)+1))
    (out/'countries.id').write_bytes(im.tobytes())
    (out/'countries.txt').write_text('\n'.join(names)+'\n')
    print(f'{len(names)} country objects, {len(shapes)} triangles, {width}x{height}')
if __name__=='__main__':bake(Path(sys.argv[1]),Path(sys.argv[2]))
