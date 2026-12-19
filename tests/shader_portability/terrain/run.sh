#!/usr/bin/env bash
# Exact stock matrix and CPU-prelit safety fixture. Shader tools stay host-side.
set -euo pipefail
if (($# != 5)); then
  echo "usage: $0 OPENSHACCCG_SOURCE PAIRED_CLI VITAGL_SOURCE VITA3K_APPDIR NEW_OUTPUT" >&2
  exit 2
fi
here=$(cd "$(dirname "$0")" && pwd)
open_src=$(realpath "$1")
cli=$(realpath "$2")
vgl=$(realpath "$3")
emu=$(realpath "$4")
mkdir "$5"; out=$(realpath "$5")
python3 "$here/extract_terrain.py" "$open_src" "$vgl" "$out/cg"
# CPU lighting is the verified Cg vertex-tint path, not stock lighting. Build
# its exact one-texture/color-array vertex state and reuse raw land fragment.
python3 - "$out/cg/sea.v.cg" "$out/cg/prelit.v.cg" <<'PY'
from pathlib import Path
import sys
a,b=map(Path,sys.argv[1:])
src=a.read_text()
assert src.count('#define has_colors 0\n')==1
b.write_text(src.replace('#define has_colors 0\n','#define has_colors 1\n',1))
PY
cp "$out/cg/land.f.cg" "$out/cg/prelit.f.cg"

mkdir "$out/home"; mkdir "$out/home"/{data,config,cache,runtime}
chmod 700 "$out/home/runtime"
export HOME="$out/home" APPDIR="$emu" QT_QPA_PLATFORM=offscreen SDL_VIDEO_DRIVER=offscreen SDL_AUDIO_DRIVER=dummy
export XDG_DATA_HOME="$HOME/data" XDG_CONFIG_HOME="$HOME/config" XDG_CACHE_HOME="$HOME/cache" XDG_RUNTIME_DIR="$HOME/runtime"
for cg in "$out/cg"/*.cg; do
  case "$cg" in *.v.cg) stage=vertex ;; *) stage=fragment ;; esac
  gxp=${cg%.cg}.gxp
  "$cli" --stage "$stage" "$cg" "$gxp" >"$gxp.compile.log" 2>&1
  timeout 20 "$emu/lib/ld-linux-x86-64.so.2" \
    --library-path "$emu/lib:$emu/lib/pulseaudio:$emu/lib/libproxy:$emu/lib/mbedtls3" \
    "$emu/shared/bin/Vita3K" --recompile-shader "$gxp" >"$gxp.glsl.log" 2>&1
  grep -q '^#version 430' "$gxp.glsl.log"
  python3 "$open_src/tools/gxp_info.py" --json "$gxp" >"$gxp.json"
  printf '%s\t%s bytes\n' "$(basename "$gxp")" "$(wc -c <"$gxp")"
done | tee "$out/compile.tsv"

mkdir "$out/raw" "$out/raw-stock" "$out/prelit"
# A sampled result, not a hardcoded failure expectation. Report if a different
# compiler actually achieves pixel parity for the full, exact stock land shader.
LIBGL_ALWAYS_SOFTWARE=1 python3 "$here/check_terrain.py" "$out/raw" land "$out/cg"   >"$out/raw/result.txt" 2>&1
cat "$out/raw/result.txt"
LIBGL_ALWAYS_SOFTWARE=1 python3 "$here/check_terrain.py" "$out/raw-stock" land "$out/cg" stock-land   >"$out/raw-stock/result.txt" 2>&1
cat "$out/raw-stock/result.txt"
LIBGL_ALWAYS_SOFTWARE=1 python3 "$here/check_prelit.py" "$out/prelit"   "$out/cg/prelit.v.gxp.glsl.log" "$out/cg/prelit.f.gxp.glsl.log" | tee "$out/prelit/result.txt"
