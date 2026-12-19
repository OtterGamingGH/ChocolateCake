"""Bake the original bonus prefabs and their original symbols for the map."""
from pathlib import Path
import sys
import bubble_art
import UnityPy
from PIL import Image

def bake(data,dest):
    objects=UnityPy.load(str(data/'sharedassets0.assets')).assets[0].objects
    level=UnityPy.load(str(data/'level0')).assets[0].objects
    bubble_art.bake(data,objects,level,dest)
    # Open and closed material pairs used by Airport_Object and Seaport_Object.
    hubs=Image.new('RGBA',(128,32))
    for j,key in enumerate((248,251,249,252)):
        mat=objects[key].read().m_SavedProperties
        tex=dict(mat.m_TexEnvs)['_MainTex'].m_Texture.deref().read().image
        hubs.paste(tex.convert('RGBA').resize((32,32),Image.Resampling.LANCZOS),(32*j,0))
    dest.with_name('hubs.rgba').write_bytes(hubs.tobytes())


if __name__=='__main__':bake(Path(sys.argv[1]),Path(sys.argv[2]))
