#!/usr/bin/env bash
set -euo pipefail
: "${VITASDK:?Set VitaSDK prefix}"
export PATH="$VITASDK/bin:$PATH"
here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../.." && pwd)
tc=$(realpath "${1:?original pinned vitaGL toolchain directory}")
bin=$(realpath "${2:?prepared open shader or exact NGUI GXP directory}")
out=$(realpath -m "${3:?fresh output directory}")
mkdir "$out"
tar -xOf "$tc/licenses/vitaGL-76f43e6-source.tar.xz" vitaGL-76f43e6/source/vitaGL.h > "$out/vitaGL.h"
flags=(-O2 -Wall -Wextra -Werror -fno-short-enums -ffunction-sections -fdata-sections -I"$repo/vita" -I"$bin" -I"$out")
id=CCOPN0001
title='ChocolateCake Open Launch Fixture'
extra=()
if [[ ${CC_OPEN_NGUI_TEST:-0} == 1 ]]; then
    id=CCOPN0003
    title='ChocolateCake Open Tint Fixture'
    ngui="$repo/tests/shader_portability/ngui_tint"
    python3 "$ngui/embed_gxp.py" "$bin" "$out/pair.inc"
    arm-vita-eabi-gcc "${flags[@]}" -c "$ngui/draw_vita.c" -o "$out/main.o"
elif [[ ${CC_OPEN_SOLID_TEST:-0} != 1 ]]; then
    arm-vita-eabi-g++ -std=gnu++17 "${flags[@]}" -c "$repo/vita/open_launch_cache.cpp" -o "$out/cache.o"
    arm-vita-eabi-gcc "${flags[@]}" -c "$repo/vita/open_launch_draw.c" -o "$out/draw.o"
    extra=("$out/draw.o" "$out/cache.o" "$bin/libcc-open-vsc.a")
fi
if [[ $id == CCOPN0003 ]]; then
    :
elif [[ ${CC_OPEN_SOLID_TEST:-0} == 1 ]]; then
    id=CCOPN0005
    title='ChocolateCake Open Solid Fixture'
    extra=("$out/solid.o" "$out/graphics.o")
    python3 "$repo/tools/prepare-open-solid.py" "$bin" "$out/open_solid.inc"
    arm-vita-eabi-gcc "${flags[@]}" -c "$here/solid_vita.c" -o "$out/main.o"
    arm-vita-eabi-gcc "${flags[@]}" -c "$repo/vita/open_solid_draw.c" -o "$out/solid.o"
    arm-vita-eabi-gcc "${flags[@]}" -DCC_OPEN_SOLID_SHADER -c "$repo/vita/graphics.c" -o "$out/graphics.o"
elif [[ ${CC_OPEN_RGBA_TEST:-0} == 1 || ${CC_OPEN_NV12_TEST:-0} == 1 ]]; then
    id=CCOPN0002
    title='ChocolateCake Open RGBA Fixture'
    route=rgba_vita.c
    video_flags=()
    if [[ ${CC_OPEN_NV12_TEST:-0} == 1 ]]; then
        id=CCOPN0004
        title='ChocolateCake Open NV12 Fixture'
        route=nv12_vita.c
        video_flags=(-DCC_OPEN_NV12_SHADER)
    fi
    arm-vita-eabi-gcc "${flags[@]}" -c "$here/$route" -o "$out/main.o"
    arm-vita-eabi-gcc "${flags[@]}" -DCC_OPEN_LAUNCH_SHADER "${video_flags[@]}" \
        '-DCC_MEDIA="ux0:data/cc-open-launch-fixture"' \
        '-DCC_OPEN_RGBA_CACHE="ux0:data/cc-open-launch-fixture/cache"' \
        -c "$repo/vita/graphics.c" -o "$out/graphics.o"
    extra+=("$out/graphics.o")
else
    arm-vita-eabi-gcc "${flags[@]}" -DCC_LAUNCH_PIXEL_TEST="${CC_LAUNCH_PIXEL_TEST:-0}" -c "$here/draw_vita.c" -o "$out/main.o"
fi
arm-vita-eabi-g++ -Wl,-q,-z,nocopyreloc,--no-enum-size-warning,--gc-sections -L"$tc/lib" \
    "$out/main.o" "${extra[@]}" -Wl,--start-group \
    -lvitaGL -lvitashark -lSceShaccCgExt -lmathneon -lSceShaccCg_stub -lSceDisplay_stub \
    -lSceGxm_stub -lSceCommonDialog_stub -lSceSysmem_stub -lSceKernelModulemgr_stub \
    -lSceKernelThreadMgr_stub -lSceAppMgr_stub -lScePower_stub -lSceRtc_stub -lSceSysmodule_stub \
    -lSceKernelDmacMgr_stub -lSceLibKernel_stub -lSceAppUtil_stub -lSceTouch_stub -lSceCtrl_stub \
    -ltaihen_stub -lkubridge_stub_weak -lmbedcrypto -lz -lm -lpthread -lc -lstdc++ \
    -Wl,--end-group -o "$out/draw.elf"
vita-elf-create -s "$out/draw.elf" "$out/draw.velf"
vita-make-fself -c "$out/draw.velf" "$out/eboot.bin"
vita-mksfoex -s TITLE_ID="$id" -s APP_VER=01.00 "$title" "$out/param.sfo"
vita-pack-vpk -s "$out/param.sfo" -b "$out/eboot.bin" "$out/draw.vpk"
