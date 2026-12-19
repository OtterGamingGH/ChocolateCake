#!/usr/bin/env bash
# Offline GXP->GLSL, then render the emitted GLSL on desktop Mesa.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
if (($# != 2)); then echo "Usage: $0 Vita3K-AppDir fixture-output-directory" >&2; exit 2; fi
emu=$(realpath "$1")
out=$(realpath "$2")
emuhome=$(mktemp -d)
trap 'rm -rf -- "$emuhome"' EXIT
export HOME=$emuhome APPDIR=$emu QT_QPA_PLATFORM=offscreen SDL_VIDEO_DRIVER=offscreen SDL_AUDIO_DRIVER=dummy
export XDG_DATA_HOME=$HOME/data XDG_CONFIG_HOME=$HOME/config XDG_CACHE_HOME=$HOME/cache XDG_RUNTIME_DIR=$HOME/runtime
mkdir -p "$XDG_DATA_HOME" "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME" "$XDG_RUNTIME_DIR"
chmod 700 "$XDG_RUNTIME_DIR"
for f in "$out"/texture.{vert,frag}.gxp; do
    timeout 30 "$emu/lib/ld-linux-x86-64.so.2" \
      --library-path "$emu/lib:$emu/lib/pulseaudio:$emu/lib/libproxy:$emu/lib/mbedtls3" \
      "$emu/shared/bin/Vita3K" --recompile-shader "$f" > "$f.vita3k.log" 2>&1
    grep -q '^#version 430' "$f.vita3k.log"
done
LIBGL_ALWAYS_SOFTWARE=1 python3 "$here/check_translated_draw.py" "$out/texture.vert.gxp.vita3k.log" "$out/texture.frag.gxp.vita3k.log"
