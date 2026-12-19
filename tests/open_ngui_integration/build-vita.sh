#!/usr/bin/env bash
set -euo pipefail
: "${VITASDK:?Set VitaSDK prefix}"
export PATH="$VITASDK/bin:$PATH"
here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../.." && pwd)
tc=$(realpath "${1:?original pinned vitaGL toolchain directory}")
bin=$(realpath "${2:?exact NGUI pair folder}")
out=$(realpath -m "${3:?fresh output directory}")
mkdir "$out"
tar -xOf "$tc/licenses/vitaGL-76f43e6-source.tar.xz" vitaGL-76f43e6/source/vitaGL.h > "$out/vitaGL.h"
python3 "$repo/tests/shader_portability/ngui_tint/embed_gxp.py" "$bin" "$out/open_ngui_pair.inc"
flags=(-O2 -Wall -Wextra -fno-short-enums -ffunction-sections -fdata-sections -I"$repo/vita" -I"$out" -DCC_OPEN_NGUI_SHADER)
arm-vita-eabi-gcc "${flags[@]}" -Werror -c "$repo/vita/open_ngui.c" -o "$out/ngui.o"
arm-vita-eabi-gcc "${flags[@]}" -c "$repo/vita/graphics.c" -o "$out/graphics.o"
arm-vita-eabi-gcc "${flags[@]}" -Werror -DCC_NGUI_FIXTURE_FRAMES="${CC_NGUI_FIXTURE_FRAMES:-1}" -c "$here/fixture.c" -o "$out/main.o"
arm-vita-eabi-g++ -Wl,-q,-z,nocopyreloc,--no-enum-size-warning,--gc-sections,--defsym,__sce_headroom=0x10000 -L"$tc/lib" \
    "$out/"{main,graphics,ngui}.o -Wl,--start-group \
    -lvitaGL -lvitashark -lSceShaccCgExt -lmathneon -lSceShaccCg_stub -lSceDisplay_stub \
    -lSceGxm_stub -lSceCommonDialog_stub -lSceSysmem_stub -lSceKernelModulemgr_stub \
    -lSceKernelThreadMgr_stub -lSceAppMgr_stub -lScePower_stub -lSceRtc_stub -lSceSysmodule_stub \
    -lSceKernelDmacMgr_stub -lSceLibKernel_stub -lSceAppUtil_stub -lSceTouch_stub -lSceCtrl_stub \
    -ltaihen_stub -lkubridge_stub_weak -lz -lm -lpthread -lc -lstdc++ \
    -Wl,--end-group -o "$out/draw.elf"
vita-elf-create -s "$out/draw.elf" "$out/draw.velf"
vita-make-fself -c "$out/draw.velf" "$out/eboot.bin"
vita-mksfoex -s TITLE_ID=CCAO00005 -s APP_VER=01.00 'ChocolateCake NGUI Fixture' "$out/param.sfo"
vita-pack-vpk -s "$out/param.sfo" -b "$out/eboot.bin" "$out/draw.vpk"
