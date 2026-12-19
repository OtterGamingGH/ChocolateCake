#!/usr/bin/env bash
# Experimental AOT player. Inputs are separate from the Mono package and saves.
set -euo pipefail
stage=$(realpath "${1:?complete staging directory}")
generated=$(realpath "${2:?generated C++ directory}")
radical=$(realpath "${3:?pinned Radical source checkout}")
dn2cpp=$(realpath "${4:?patched dn2cpp source checkout}")
out=$(realpath -m "${5:?fresh output directory}")
repo=$(cd "$(dirname "$0")/.." && pwd)
entry=$(sed -nE 's/^int32_t (Player_Main_m[0-9]+)\(Dn2CppArrayRef\* a0\);$/\1/p' "$generated/generated.h")
[[ $entry =~ ^Player_Main_m[0-9]+$ ]]
[[ -f "$stage/plugin/translated.c" && ! -e "$out" ]]
mkdir "$out"
mkdir "$out"/{native,emitted}
cp "$stage/vita-compact/menu_index.h" "$out/native/"
python3 "$repo/tools/vita_package.py" "$stage" "$out/native"
read -r -a desktop_includes <<< "${CC_AOT_HOST_CPPFLAGS:-$(pkg-config --cflags sdl2 gl libcurl)}"
read -r -a desktop_libs <<< "${CC_AOT_HOST_LIBS:--lSDL2 -lGL -lcurl -lz}"
flags=(-O2 -g0 -ffunction-sections -fdata-sections -ffp-contract=off -DCC_GL_HOST -DCC_RADICAL -DCC_DESKTOP -DCC_AOT -DCC_EXTERNAL_DATA -I"$out/native" -I"$repo/vita" -I"$repo/plugin" -I"$repo/tests/audio" -I"$stage")
if [[ ${CC_PROFILE:-0} == 1 ]]; then flags+=(-DCC_PROFILE); fi
objects=()
for src in linux/player.c vita/{frontend,runtime,graphics,font,menu_assets,profile,audio,check_data}.c; do
    obj="$out/native/$(basename "$src").o"
    cc "${flags[@]}" "${desktop_includes[@]}" -c "$repo/$src" -o "$obj"
    objects+=("$obj")
done
for src in hybrid/{latch,input/input,core/log}.cpp; do
    obj="$out/native/$(basename "$src").o"
    c++ -std=c++20 -O2 -ffunction-sections -fdata-sections -I"$repo/hybrid" -c "$repo/$src" -o "$obj"
    objects+=("$obj")
done
cc -w -O1 -ffp-contract=off -I"$repo/plugin" -c "$stage/plugin/translated.c" -o "$out/native/plugin.o"
objects+=("$out/native/plugin.o")
# Scope the source view to the generated code and the host bridge. Never ship
# it or add it to Git: it is derived from the user's local game assembly.
for f in "$generated"/generated*; do ln -s "$f" "$out/emitted/"; done
bridge="$radical/runtime/dn2cpp"
ln -s "$radical/runtime/core" "$out/core"
cp "$bridge/"{dn2cpp_radical.h,win32_shim_logic.h} "$out/emitted/"
cp "$bridge/dn2cpp_radical.cpp" "$out/emitted/generated_radical_bridge.cpp"
cp "$repo/vita/vm.h" "$out/emitted/"
{ printf '#define CC_AOT 1\n#define CC_AOT_ENTRY %s\n' "$entry"; cat "$repo/vita/vm_aot.cpp"; } > "$out/emitted/generated_cake_vm.cpp"
libs=("${objects[@]}" "${desktop_libs[@]}")
link_libs=$(printf '%q ' "${libs[@]}")
cmake -S "$dn2cpp/runtime" -B "$out/build" -G Ninja \
    -DCMAKE_BUILD_TYPE=Release -DCMAKE_CXX_FLAGS_RELEASE="-O0 -g0 -DNDEBUG" \
    -DDN2CPP_APP_DIR="$out/emitted" -DDN2CPP_APP_NAME=player-aot -DDN2CPP_STRIP=OFF \
    -DDN2CPP_APP_LINK_FLAGS="-Wl,--wrap=_Z22dn2cpp_pinvoke_resolvePKcS0_S0_ii" \
    -DDN2CPP_APP_LINK_LIBS="$link_libs" -DDN2CPP_GC_BACKEND=upstream \
    -DDN2CPP_USE_CURL=OFF -DDN2CPP_USE_HIGHWAY=OFF \
    -DDN2CPP_USE_ZLIB=OFF -DDN2CPP_USE_BROTLI=OFF -DDN2CPP_USE_ZSTD=OFF
cmake --build "$out/build" --parallel "${JOBS:-3}"
