#!/usr/bin/env bash
# render.sh STAGE ORIGINAL_DATA EMPTY_OUTPUT
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
stage=$(realpath "$1")
data=$(realpath "$2")
out=$(realpath -m "$3")
mkdir "$out"
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
extra=()
case "${CC_RENDER_TRACE:-normal}" in
    touch) extra+=(-DCC_TOUCH_TEST);;
    profile) extra+=(-DCC_BENCHMARK -DCC_PROFILE);;
    normal) ;;
    *) exit 2;;
esac
cc "${extra[@]}" -O2 -w -DCC_GL_HOST -ffp-contract=off -I"$here/vita" -I"$here/plugin" -I"$stage" \
    "$here/tests/render.c" "$here"/vita/{frontend,runtime,graphics,font,menu_assets,profile}.c \
    "$stage/plugin/translated.c" -Wl,--wrap=cc_menu,--wrap=cc_present_ngui,--wrap=cc_campaign \
    $(pkg-config --cflags --libs monosgen-2 egl gl) -lz -lm -lstdc++ -o "$build/player"
mkdir -p "$build/ux0:data/Evolved"
ln -s "$stage" "$build/app0:"
for item in bindings.tsv level0.bin texts.bin texts.tsv countries.id countries.txt rear.rgba; do
    ln -s "$stage/$item" "$build/ux0:data/Evolved/$item"
done
ln -s "$data" "$build/ux0:data/Evolved/PlagueIncEvolved_Data"
prefix=$(pkg-config --variable=prefix monosgen-2)
cd "$build"
EGL_PLATFORM=surfaceless LIBGL_ALWAYS_SOFTWARE=1 ./player "$prefix/lib" "$prefix/etc" "$stage/Managed/Player.exe"
if [[ ${CC_RENDER_TRACE:-normal} == profile ]]; then exit 0; fi
python3 - "$out" <<'PY'
from pathlib import Path
from PIL import Image
import sys
for name in ('title','single','map'):
    raw=Path(name+'.raw').read_bytes()
    image=Image.frombytes('RGBA',(960,544),raw).transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    image.save(Path(sys.argv[1])/(name+'.png'))
PY
