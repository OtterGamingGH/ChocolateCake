#!/bin/bash
set -eu
stage=$(realpath "$1")
mkdir -p "$2"
out=$(realpath "$2")
cd "$(dirname "$0")/.."
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
flags=(-O2 -ffunction-sections -fdata-sections -ffp-contract=off -DCC_GL_HOST -DCC_RADICAL -DCC_DESKTOP -I"$out" -Ivita -Iplugin -Itests/audio -I"$stage")
units=(linux/player.c vita/{frontend,runtime,graphics,font,menu_assets,profile,audio}.c)
if [[ ${CC_PROFILE:-0} == 1 ]]; then flags+=(-DCC_PROFILE); fi
if [[ ${CC_EXTERNAL_DATA:-0} == 1 ]]; then
 # Exercise the actual Vita file list, offsets and paths with the desktop renderer.
 cp "$stage/vita-compact/menu_index.h" "$out/"
 python3 tools/vita_package.py "$stage" "$out"
 flags+=(-DCC_EXTERNAL_DATA)
 units+=(vita/check_data.c)
fi
for src in "${units[@]}"; do
 cc "${flags[@]}" $(pkg-config --cflags monosgen-2) -c "$src" -o "$tmp/$(basename "$src").o"
done
for src in hybrid/{latch,input/input,core/log}.cpp; do
 c++ -std=c++20 -O2 -ffunction-sections -fdata-sections -Ihybrid -c "$src" -o "$tmp/$(basename "$src").o"
done
cc -w -O1 -ffp-contract=off -Iplugin -c "$stage/plugin/translated.c" -o "$tmp/translated.o"
c++ -Wl,--gc-sections "$tmp"/*.o $(pkg-config --libs monosgen-2 gl) -lSDL2 -lcurl -lz -pthread -lm -o "$out/player"
