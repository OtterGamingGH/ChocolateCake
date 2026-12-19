"""Generate disposable fixture input; do not check GXP output into Git."""
from hashlib import sha256
from pathlib import Path
import sys

source, output = map(Path, sys.argv[1:])
stages = [
    ('v', 'vertex', 452, '957dfae6a347f9fe9f00f3bbcd5ead643c15438b39e06c90414f41a8c43c2401'),
    ('f', 'fragment', 296, '2dd4dd2fa66b3609c506b0901a8821cb09b42c459d57ad544e1f8dac6bd754e7'),
]
rows = []
for ext, stage, size, digest in stages:
    data = (source / f'ngui.{ext}.gxp').read_bytes()
    if len(data) != size or sha256(data).hexdigest() != digest:
        raise SystemExit(f'Unexpected {stage} test input; run the pinned exact-pair compiler first')
    rows.append(f'static const unsigned char cc_{stage}_gxp[] __attribute__((aligned(16)))={{')
    rows.extend(','.join(str(x) for x in data[i:i+16]) + ',' for i in range(0, len(data), 16))
    rows.append('};')
with output.open('x') as out:
    out.write('\n'.join(rows)+'\n')
