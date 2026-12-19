"""Extract the two Classic vehicle meshes and their shared material."""
from pathlib import Path
import gzip
import struct
import sys
import numpy as np
from PIL import Image
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

def export(data, target):
    objects = UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    with gzip.GzipFile(target,'wb',compresslevel=3,mtime=0) as out:
        material_id = None
        for name in ('Plane_01_LP(opt)', 'Boat_Mesh(opt)'):
            obj = next(r.read() for r in objects.values() if r.type.name=='GameObject' and r.peek_name()==name)
            parts = {c.component.deref().type.name:c.component.deref().read(check_read=False) for c in obj.m_Component}
            tex = dict(parts['MeshRenderer'].m_Materials[0].deref().read().m_SavedProperties.m_TexEnvs)['_MainTex'].m_Texture
            if material_id is None:
                material_id = tex.m_PathID
                out.write(b'CCV1')
                image = tex.deref().read().image.convert('RGB').resize((256,256),Image.Resampling.LANCZOS)
                out.write(image.transpose(Image.Transpose.FLIP_TOP_BOTTOM).convert('RGBA').tobytes())
            assert tex.m_PathID == material_id
            mesh = MeshHandler(parts['MeshFilter'].m_Mesh.deref().read())
            mesh.process()
            points = np.asarray(mesh.m_Vertices)
            uv = np.asarray(mesh.m_UV0)
            x,y,z = points.T
            # Local forward lies along Y on the plane and Z on the boat.
            coords = np.column_stack((x,-y,z) if name.startswith('Plane') else (x*1.3,-z,y))
            coords -= (coords.min(0)+coords.max(0))/2
            coords *= 10/max(np.ptp(coords,axis=0))
            faces = np.asarray(mesh.get_triangles()[0],dtype='<u2')
            faces = faces[np.argsort(coords[faces,2].mean(axis=1))]
            assert 0<len(points)<=1024 and faces.size<=4096 and faces.max()<len(points)
            out.write(struct.pack('<II',len(points),faces.size))
            out.write(np.column_stack((coords,uv[:,:2])).astype('<f4').tobytes())
            out.write(faces.tobytes())

if __name__=='__main__':export(Path(sys.argv[1]),Path(sys.argv[2]))
