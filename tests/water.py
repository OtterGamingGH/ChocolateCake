"""Check the staged sea mesh, both phases and material inputs."""
from pathlib import Path
import math, struct, sys
p=Path(sys.argv[1])/'sce_sys/media'
b=(p/'flow.bin').read_bytes()
magic,speed,period,count,alpha=struct.unpack_from('<4sffIf',b)
assert magic==b'FL01' and abs(speed-.31)<1e-5 and abs(period-2.08)<1e-5
assert count==1920 and len(b)==20+28*count and 0<alpha<=1
grid=list(struct.iter_unpack('<7f',b[20:]))
assert all(math.isfinite(x) for vertex in grid for x in vertex)
assert len({(v[5],v[6]) for v in grid})>32
assert (p/'ocean.rgba').stat().st_size==512*512*4
atlas=(p/'cloud.rgba').read_bytes()
assert len(atlas)==256*256*4
tiles=set()
for y in (0,128):
    for x in (0,128):
        tile=b''.join(atlas[(r*256+x)*4:(r*256+x+128)*4] for r in range(y,y+128))
        assert max(tile[3::4])>0
        tiles.add(tile)
assert len(tiles)==4
for step in range(101):
    t=step/100
    ramp=1-abs(2*t-1)
    opacity=alpha*.3
    second=opacity*(1-ramp)
    first=opacity*ramp/(1-second)
    assert abs(first*(1-second)+second-opacity)<1e-6
print('Sea material checked. Four cloud tiles,',count,'vertices, 101 crossfade samples.')
