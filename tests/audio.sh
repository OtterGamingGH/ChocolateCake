#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
source_dir=$(realpath "${CC_AUDIO_SOURCE:-$here/vita}")
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
cd "$build"
python3 - <<'PY'
from array import array
from pathlib import Path
d=Path('app0:/sce_sys/media')
d.mkdir(parents=True)
for name in 'menu_music standard_music menu evolve devolve dna infect cure start dna_spawn infect_spawn cure_spawn'.split():
    if 'music' in name:
        samples=[int(12000-24000*i/5002) for i in range(5003)]
    else:
        samples=[24000]*3631
    (d/(name+'.pcm')).write_bytes(array('h',(v for s in samples for v in (s,s))).tobytes())
PY
cc -O2 -pthread -I"$here/tests/audio" -I"$source_dir" "$here/tests/audio/output.c" "$source_dir/audio.c" -Wl,--wrap=fread -o output
./output "$@"
