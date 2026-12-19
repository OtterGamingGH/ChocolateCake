#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
emu=$(realpath "${1:?Vita3K Linux AppDir}")
cache=$(realpath "${2:?generated launch GXP cache directory}")
out=$(realpath -m "${3:?fresh output directory}")
mkdir "$out"
export HOME="$out" APPDIR="$emu" QT_QPA_PLATFORM=offscreen SDL_VIDEO_DRIVER=offscreen SDL_AUDIO_DRIVER=dummy
export XDG_DATA_HOME="$out/data" XDG_CONFIG_HOME="$out/config" XDG_CACHE_HOME="$out/cache" XDG_RUNTIME_DIR="$out/runtime"
mkdir -p "$XDG_DATA_HOME" "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME" "$XDG_RUNTIME_DIR"
chmod 700 "$XDG_RUNTIME_DIR"
vertex="$cache/v1-54b088dc5590d962158c00406eebfefab011d479a21ce384f7505074aa3db320.gxp"
fragment="$cache/v1-33b8f21cce319fb9178d08360a6c5f8d09cbfddf8f8a5bdf13cff880bfd7d2c4.gxp"
for stage in vertex fragment; do
    f=${!stage}
    timeout 30 "$emu/lib/ld-linux-x86-64.so.2" --library-path "$emu/lib:$emu/lib/pulseaudio:$emu/lib/libproxy:$emu/lib/mbedtls3" \
        "$emu/shared/bin/Vita3K" --recompile-shader "$f" > "$out/$stage.log" 2>&1
    grep -q '^#version 430' "$out/$stage.log"
done
LIBGL_ALWAYS_SOFTWARE=1 python3 "$here/check_linux_draw.py" "$out/vertex.log" "$out/fragment.log"
