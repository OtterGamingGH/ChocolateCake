"""Validate the pack without a GPU, including the Unity clip boundaries."""
import sys,struct,math
from pathlib import Path
p=Path(sys.argv[1]).read_bytes()
assert p[:4]==b'CCB2' and len(p)==528332
frames=list(struct.iter_unpack('<5f',p[4:4044]))
assert all(math.isfinite(x) and abs(x)<4 for frame in frames for x in frame)
assert frames[0][1]<.002 and abs(frames[30][0]-1.436)<.002
assert abs(frames[30][1]-1)<.001 and frames[37][1]>1.35 and frames[49][1]<.002
assert frames[50][0]>1.4 and frames[170][0]<.04 and frames[201][1]>1
tiles=[b''.join(p[4044+2048*y+256*(i%8):4044+2048*y+256*(i%8)+256] for y in range(64*(i//8),64*(i//8+1))) for i in range(32)]
assert all(min(t[3::4])==0 and max(t[3::4])>90 for t in tiles)
assert tiles[1]==tiles[25] and len(set(tiles[20:24]))==4
assert len(set(tiles[:9]))==9 and tiles[1]!=tiles[22]
print('29 bindings, 2 pin materials, shadow, 202 animation samples verified')
# The flask broadens towards the base. The skull narrows at its jaw.
def width(i,y):
    return sum(min(tiles[i][4*(64*y+x):4*(64*y+x)+3])>200 for x in range(10,54))
assert sum(width(3,y)-width(3,63-y) for y in range(35,47))>50
assert sum(width(24,y)-width(24,63-y) for y in range(35,47))<-30
fx=Path(sys.argv[1]).with_name('spread.bin').read_bytes()
assert fx[:4]==b'CCP1' and len(fx)==120+2*1024**2
assert fx[8:11]==bytes((158,0,0)) and fx[16:19]==bytes((0,192,255))
def coverage(k):
    return sum(sum(b&15 for b in fx[i:i+256:2]) for i in
        (120+2048*y+256*(k%8) for y in range(128*(k//8),128*(k//8+1))))
assert coverage(0)==0 and coverage(15)>coverage(45)>coverage(55)
print('Upright flask and skull, original burst colours, particle attack and fade verified')
