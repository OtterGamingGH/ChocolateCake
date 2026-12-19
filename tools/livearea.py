"""Use the supplied LiveArea without rebuilding it from Windows textures."""
import gzip
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import UnityPy
from PIL import Image

def install(stage):
    artwork=Path(__file__).resolve().parents[1]/"livearea"
    sysdir=stage/"sce_sys"
    for name in ("icon0.png","pic0.png","livearea/contents/template.xml",
                 "livearea/contents/bg0.png","livearea/contents/startup.png"):
        target=sysdir/name
        target.parent.mkdir(exist_ok=True,parents=True)
        shutil.copyfile(artwork/name,target)
    with Image.open(sysdir/"pic0.png") as splash:
        if splash.size!=(960,544):raise ValueError("pic0 must be 960 by 544")
        # Cache the decoded launch frame for the movie transition.
        (sysdir/"media/launch.gz").write_bytes(gzip.compress(splash.convert("RGBA").tobytes(),mtime=0))

def build(stage,data):
    sysdir=stage/'sce_sys'
    install(stage)
    objects=UnityPy.load(str(data/'resources.assets')).assets[0].objects
    clip=next(o.read() for o in objects.values() if o.type.name=='VideoClip' and o.peek_name()=='PLAGUE_Intro_720_Q7_Q3')
    ref=clip.m_ExternalResources
    with tempfile.TemporaryDirectory() as tmp:
        source=Path(tmp)/'opening.webm'
        with (data/Path(ref.m_Source).name).open('rb') as f:
            f.seek(ref.m_Offset);source.write_bytes(f.read(ref.m_Size))
        target=sysdir/'media/intro.mp4'
        ff=['ffmpeg','-loglevel','error','-y','-i',str(source)]
        subprocess.run(ff+['-vf','scale=960:540','-c:v','libx264','-preset','veryfast','-profile:v','baseline',
                            '-level:v','3.1','-pix_fmt','yuv420p','-crf','22','-c:a','aac','-ar','48000',
                            '-ac','2','-movflags','+faststart',str(target)],check=True)

if __name__=='__main__':build(Path(sys.argv[1]),Path(sys.argv[2]))
