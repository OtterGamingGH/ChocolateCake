#!/usr/bin/env bash
set -euo pipefail
: "${VITASDK:?Set VitaSDK prefix}"
export PATH="$VITASDK/bin:$PATH"
here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../.." && pwd)
tc=$(realpath "${1:?original pinned vitaGL toolchain directory}")
bin=$(realpath "${2:?prepared open shader input directory}")
out=$(realpath -m "${3:?fresh output directory}")
mkdir "$out"
tar -xOf "$tc/licenses/vitaGL-76f43e6-source.tar.xz" vitaGL-76f43e6/source/vitaGL.h > "$out/vitaGL.h"
flags=(-O2 -Wall -Wextra -Werror -fno-short-enums -I"$repo/vita" -I"$bin" -I"$out")
arm-vita-eabi-g++ -std=gnu++17 "${flags[@]}" -c "$repo/vita/open_launch_cache.cpp" -o "$out/cache.o"
arm-vita-eabi-gcc "${flags[@]}" -c "$repo/vita/open_launch_draw.c" -o "$out/draw.o"
arm-vita-eabi-gcc "${flags[@]}" -DCC_LAUNCH_PIXEL_TEST="${CC_LAUNCH_PIXEL_TEST:-0}" -c "$here/draw_vita.c" -o "$out/main.o"
arm-vita-eabi-g++ -Wl,-q,-z,nocopyreloc,--no-enum-size-warning,--gc-sections -L"$tc/lib" \
    "$out/"{main,draw,cache}.o "$bin/libcc-open-vsc.a" -Wl,--start-group \
    -lvitaGL -lvitashark -lSceShaccCgExt -lmathneon -lSceShaccCg_stub -lSceDisplay_stub \
    -lSceGxm_stub -lSceCommonDialog_stub -lSceSysmem_stub -lSceKernelModulemgr_stub \
    -lSceKernelThreadMgr_stub -lSceAppMgr_stub -lScePower_stub -lSceRtc_stub -lSceSysmodule_stub \
    -lSceKernelDmacMgr_stub -lSceLibKernel_stub -lSceAppUtil_stub -lSceTouch_stub -lSceCtrl_stub \
    -ltaihen_stub -lkubridge_stub_weak -lmbedcrypto -lz -lm -lpthread -lc -lstdc++ \
    -Wl,--end-group -o "$out/draw.elf"
vita-elf-create -s "$out/draw.elf" "$out/draw.velf"
vita-make-fself -c "$out/draw.velf" "$out/eboot.bin"
vita-mksfoex -s TITLE_ID=CCOPN0001 -s APP_VER=01.00 'ChocolateCake Open Launch Fixture' "$out/param.sfo"
vita-pack-vpk -s "$out/param.sfo" -b "$out/eboot.bin" "$out/draw.vpk"
