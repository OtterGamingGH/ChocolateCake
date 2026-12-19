"""Independent RGB reference for the hosted Vita3K integration fixture.

Input must be the actual 960x544 emulator presentation capture. Never use
this comparison to label the separate missing-compiler screen as a game frame.
"""
import math
import sys
from PIL import Image

BG = (14, 24, 41)
TINTS = [(255,164,129,233),(131,224,255,225),(170,234,187,200),(255,216,162,240),
         (140,212,255,210),(255,192,139,236),(203,164,245,220),(148,237,197,194)]


def atlas(x, y, pm):
    x, y = min(31,max(0,x)), min(31,max(0,y))
    a = 217 if (x//4+y//4)&1 else 118
    rgb = [255 if x<16 else 105,221 if y<16 else 179,188 if (x<16)==(y<16) else 255]
    if x in (0,31) or y in (0,31):
        rgb, a = [255,248,232], 255
    return [*((c*a+127)//255 if pm else c for c in rgb),a]


def sample(u, v, pm):
    x, y = 32*u-.5, 32*v-.5
    ix, iy = math.floor(x), math.floor(y)
    fx, fy = x-ix, y-iy
    a, b, c, d = (atlas(ix+i,iy+j,pm) for i,j in ((0,0),(1,0),(0,1),(1,1)))
    return [(aa*(1-fx)+bb*fx)*(1-fy)+(cc*(1-fx)+dd*fx)*fy for aa,bb,cc,dd in zip(a,b,c,d)]


def reference(x, y, pm, bottom):
    tx = (x+.5-(521 if pm else 73))/365
    ty = (y+.5-(260 if bottom else 93))/(155 if bottom else 145)
    tint = TINTS[4:] if bottom else TINTS[:4]
    weights = (1-tx-ty,tx,0,ty) if tx+ty<=1 else (0,1-ty,tx+ty-1,1-tx)
    src = sample(1-tx if bottom and not pm else tx,1-ty if bottom and pm else ty,pm)
    rgba = [v*sum(w*c[i] for w,c in zip(weights,tint))/255 for i,v in enumerate(src)]
    alpha = rgba[3]/255
    return tuple(round(c*(1 if pm else alpha)+b*(1-alpha)) for c,b in zip(rgba[:3],BG))


with Image.open(sys.argv[1]) as png:
    image = png.convert("RGB")
assert image.size == (960,544), image.size
assert max(abs(c-b) for c,b in zip(image.getpixel((20,30)),BG)) <= 2, "clear color differs"
diffs = []
for pm in (False,True):
    for bottom in (False,True):
        x0, y0 = (521 if pm else 73), (260 if bottom else 93)
        for dx,dy in ((43,32),(143,62),(247,105),(306,90)):
            x,y=x0+dx,y0+dy
            observed=image.getpixel((x,y))
            expected=reference(x,y,pm,bottom)
            delta=max(abs(a-b) for a,b in zip(observed,expected))
            diffs.append(delta)
            print((x,y),"premult" if pm else "straight",observed,expected,delta)
assert max(diffs) <= 6, f"unexpected tint/blend/projection: max delta {max(diffs)}/255"
print(f"16 RGB samples meet the independent reference, max delta {max(diffs)}/255")
