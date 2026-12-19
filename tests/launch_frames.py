"""Cross-check all five LiveArea files and the rendered skip transition."""
from pathlib import Path
import sys,zipfile,gzip,io
from PIL import Image
vpk,data,shots=map(Path,sys.argv[1:])
root=Path(__file__).resolve().parents[1]/'livearea'
with zipfile.ZipFile(vpk) as f:
    files=sorted(p for p in root.rglob('*') if p.is_file())
    assert len(files)==5
    for p in files:assert p.read_bytes()==f.read('sce_sys/'+p.relative_to(root).as_posix())
    print('VPK LiveArea matches all five supplied files')
    with Image.open(io.BytesIO(f.read('sce_sys/pic0.png'))) as art:
        frame=art.convert('RGBA')
with zipfile.ZipFile(data) as f:
    assert frame.tobytes()==gzip.decompress(f.read('Evolved/Content/media/launch.gz'))
assert frame.size==(960,544)
with Image.open(shots/'launch.ppm') as pic:
    assert pic.convert('RGB').tobytes()==frame.convert('RGB').tobytes()
assert (shots/'title.ppm').read_bytes()==(shots/'skip.ppm').read_bytes()
assert (shots/'launch.ppm').read_bytes()!=(shots/'skip.ppm').read_bytes()
print('Title replaced the launch frame')
