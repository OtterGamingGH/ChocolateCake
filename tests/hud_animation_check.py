#!/usr/bin/env python3
"""Verify the speed checkmarks, animated mode glow, and static Settings."""
import argparse
from pathlib import Path
from PIL import Image

SPEEDS = {8: 1, 14: 1, 17: 2, 19: 3, 21: 2, 23: 1, 25: 0, 27: 1}
BOXES = ((885,34,899,42),(900,34,911,42),(913,34,928,42),(929,34,950,42))


def frames(root):
    return {int(f.stem.split('-')[-1]): f for f in root.glob('evolved-check.*/menu-*.ppm')}


def bright(image,box):
    image=image.crop(box).convert('RGB')
    pixels=image.get_flattened_data() if hasattr(image,'get_flattened_data') else list(image.getdata())
    return sum(min(px)>220 for px in pixels)


def verify(speed,glow,settings):
    sf=frames(speed)
    for frame,expected in SPEEDS.items():
        with Image.open(sf[frame]) as im:
            active=[i for i,box in enumerate(BOXES) if bright(im,box)>=10]
        if active!=[expected]:
            raise ValueError(f'frame {frame}: expected speed {expected}, found {active}')
    crops=set()
    for n,f in frames(glow).items():
        if 8<=n<=30:
            with Image.open(f) as im:crops.add(im.crop((550,155,696,338)).tobytes())
    if len(crops)<4:
        raise ValueError('The selected mode preview is not animating')
    if any(8<=n<=30 for n in frames(settings)):
        raise ValueError('Unchanged Settings unexpectedly presented during idle')
    return len(crops)


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('speed',type=Path)
    p.add_argument('glow',type=Path)
    p.add_argument('settings',type=Path)
    args=p.parse_args()
    print(f'PASS: all speed states, {verify(args.speed,args.glow,args.settings)} distinct glow samples, idle Settings unchanged')
