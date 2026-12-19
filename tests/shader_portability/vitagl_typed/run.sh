#!/usr/bin/env bash
# Host compiler -> offline Vita3K shader translator -> Mesa pixel parity.
set -euo pipefail
if (($# != 5)); then
  echo "usage: $0 OPENSHACCCG_SOURCE TYPED_COMPILER VITAGL_SOURCE VITA3K_APPDIR NEW_OUTPUT" >&2
  exit 2
fi
here=$(cd "$(dirname "$0")" && pwd)
open_src=$(realpath "$1")
cli=$(realpath "$2")
vgl=$(realpath "$3")
emu=$(realpath "$4")
mkdir "$5"
out=$(realpath "$5")
python3 "$here/generate_cases.py" "$open_src" "$vgl" "$out"
bash "$here/compile_matrix.sh" "$cli" "$out/exact-cg" "$out/exact"
bash "$here/compile_matrix.sh" "$cli" "$out/scoped-cg" "$out/scoped"
mkdir "$out/home"; mkdir "$out/home"/{data,config,cache,runtime}
chmod 700 "$out/home/runtime"
export HOME="$out/home" APPDIR="$emu" QT_QPA_PLATFORM=offscreen SDL_VIDEO_DRIVER=offscreen SDL_AUDIO_DRIVER=dummy
export XDG_DATA_HOME="$HOME/data" XDG_CONFIG_HOME="$HOME/config" XDG_CACHE_HOME="$HOME/cache" XDG_RUNTIME_DIR="$HOME/runtime"
for stage in v f; do
  gxp="$out/scoped/ffp_${stage}_texture1.gxp"
  test -s "$gxp"
  timeout 20 "$emu/lib/ld-linux-x86-64.so.2" \
    --library-path "$emu/lib:$emu/lib/pulseaudio:$emu/lib/libproxy:$emu/lib/mbedtls3" \
    "$emu/shared/bin/Vita3K" --recompile-shader "$gxp" > "$out/$stage.glsl.log" 2>&1
  grep -m1 '^#version 430' "$out/$stage.glsl.log"
  python3 "$open_src/tools/gxp_info.py" --json "$gxp" > "$out/$stage.gxp-info.json"
done
python3 "$here/check_reflection.py" "$out/v.gxp-info.json" "$out/f.gxp-info.json"
LIBGL_ALWAYS_SOFTWARE=1 python3 "$here/check_pixels.py" "$out/v.glsl.log" "$out/f.glsl.log" | tee "$out/pixels.txt"
