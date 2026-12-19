"""Verify a complete no-video startup span, from observed pic0 through title.

Use only when the runtime confirms the AVPlayer path was unavailable. The
original intro itself legitimately contains dark frames.
"""
from pathlib import Path
import argparse
import gzip
from io import BytesIO
import re
import sys
import numpy as np
from PIL import Image

def classify(frame, art):
    if frame.shape != art.shape:
        raise ValueError(f'Unexpected captured dimensions {frame.shape}, expected {art.shape}')
    if np.mean(frame.max(axis=-1) <= 3) >= .997:
        return 'black'
    if np.mean(np.abs(frame - art)) <= 2:
        return 'pic0'
    return 'other'

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('capture', type=Path)
    parser.add_argument('pic0', type=Path)
    args = parser.parse_args()
    runtime = (args.capture/'runtime.log').read_text(errors='replace')
    if 'Title presented. Waiting for input.' not in runtime:
        raise ValueError('The normal title was not presented')
    if ('Intro: AVPlayer module failed' not in runtime or
        any(marker in runtime for marker in ('Intro: first video frame submitted', 'Open intro: first frame submitted'))):
        raise ValueError('No-video startup check requires confirmed unavailable decoder')
    art = np.asarray(Image.open(args.pic0).convert('RGB'), dtype=np.int16)
    pictures = {}
    for path in (args.capture/'frames').iterdir():
        numbered=re.fullmatch(r'(?:frame|swap)-(\d+)\.(?:png|ppm)(?:\.gz)?', path.name)
        if numbered:
            n=int(numbered[1])
            if n not in pictures or path.suffix=='.png':
                pictures[n]=path
    sequence = []
    for n,path in sorted(pictures.items()):
        source=BytesIO(gzip.decompress(path.read_bytes())) if path.suffix=='.gz' else path
        frame = np.asarray(Image.open(source).convert('RGB'), dtype=np.int16)
        sequence.append((n, classify(frame, art)))
    pic_indices = [i for i, (_, state) in enumerate(sequence) if state == 'pic0']
    if not pic_indices:
        raise ValueError('No approved startup image visible in the capture')
    live = sequence[pic_indices[0]:]
    ids = [n for n,_ in live]
    if ids != list(range(ids[0], ids[-1]+1)):
        raise ValueError('Presentation capture has missing or duplicate frames')
    if len(live) < 3 or live[-1][1] != 'other':
        raise ValueError('Capture did not span the transition beyond pic0')
    black = [n for n,state in live if state == 'black']
    print(f'{len(live)} consecutive swaps from first approved pic0: {len(pic_indices)} pic0, black {black}')
    return 3 if black else 0

if __name__ == '__main__':
    sys.exit(main())
