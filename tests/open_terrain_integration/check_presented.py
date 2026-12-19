"""Verify the synthetic terrain fixture's genuine Vita3K RGB presentation."""
import sys
from PIL import Image

im=Image.open(sys.argv[1]).convert('RGB')
assert im.size==(960,544)
# 0.75x × 0.8y projected with +.12 clip-space X translation; viewport center
# and x=480 scissor edge. The far green draw must not replace the nearer tint.
samples={
    (50,265):(0,0,0),
    (177,265):(0,0,0),
    (178,265):(74,37,113),
    (300,265):(74,37,113),
    (479,265):(74,37,113),
    (480,265):(149,74,0),
    (600,265):(149,74,0),
    (897,265):(149,74,0),
    (898,265):(0,0,0),
    (500,53):(0,0,0),
    (500,54):(149,74,0),
    (500,489):(149,74,0),
    (500,490):(0,0,0),
}
for xy,expected in samples.items():
    got=im.getpixel(xy)
    assert max(abs(g-e) for g,e in zip(got,expected))<=1,(xy,got,expected)
print('13 Vita3K presentation pixels passed: directional tint, translated projection, depth, scissor and SRC_ALPHA.')
