#!/usr/bin/env bash
# Usage: build.sh extracted-toolchain mono-include-directory stage-directory result.vpk [result-data.zip]
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
tc=$(realpath "$1")
inc=$(realpath "$2")
stage=$(realpath "$3")
vpk=$(realpath -m "$4")
data_zip=$(realpath -m "${5:-${vpk%.vpk}-data.zip}")
: "${VITASDK:?Set VITASDK to the VitaSDK prefix}"
: "${VITASHARK_LICENSE:?Provide the license file for the linked vitaShaRK build}"
shark_license=$(realpath "$VITASHARK_LICENSE")
test -r "$shark_license" && test -s "$shark_license" || { echo "Unreadable vitaShaRK license" >&2; exit 1; }
export PATH="$VITASDK/bin:$PATH"
common="$VITASDK/share/gcc-arm-vita-eabi/samples/common"
open_solid=${CC_OPEN_SOLID_GXP:-}
if [[ -n "$open_solid" ]]; then open_solid=$(realpath "$open_solid"); fi
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
cd "$build"
tar -xOf "$tc/licenses/vitaGL-76f43e6-source.tar.xz" vitaGL-76f43e6/source/vitaGL.h >vitaGL.h
mkdir -p "$stage/sce_sys" "$stage/licenses"
cp "$here"/{certifi-LICENSE,curl-COPYING,mbedtls-LICENSE,zstd-LICENSE} "$stage/licenses/"
cp "$shark_license" "$stage/licenses/vitaShaRK-LICENSE"
cp "$here/mozilla.pem" "$stage/sce_sys/media/"
cp "$tc/licenses/"vitaGL-* "$stage/licenses/"
cp "$here/../hybrid/LICENSE" "$stage/licenses/Radical-LICENSE"
cp "$tc/licenses/Mono-LICENSE" "$stage/licenses/"
sed -n '/^This software is available under 2 licenses/,/^\*\//p' "$here/vendor/stb_truetype.h" |
    sed '$d' >"$stage/licenses/stb_truetype.txt"
cp -r "$tc/mono/lib" "$tc/mono/etc" "$stage/"
open_launch=
open_launch_lib=()
if [[ ${CC_OPEN_NV12:-0} == 1 && -z ${CC_OPEN_LAUNCH_INPUTS:-} ]]; then
    echo "CC_OPEN_NV12 needs prepared CC_OPEN_LAUNCH_INPUTS." >&2; exit 1
fi
if [[ -n ${CC_OPEN_LAUNCH_INPUTS:-} ]]; then
  open_launch=$(realpath "$CC_OPEN_LAUNCH_INPUTS")
  if [[ ! -s "$open_launch/libcc-open-vsc.a" || ! -s "$open_launch/open_launch_spv.inc" ||
        ! -s "$open_launch/LICENSE.open-shacccg" ]]; then
    echo "Incomplete CC_OPEN_LAUNCH_INPUTS. Run tools/prepare-open-launch.sh first." >&2
    exit 1
  fi
  # Licenses are part of the signed-off package inventory, so stage the
  # notice before computing the manifest checked by the native launcher.
  cp "$open_launch/LICENSE.open-shacccg" "$stage/licenses/open-shacccg-LICENSE"
  open_launch_lib=("$open_launch/libcc-open-vsc.a")
fi
if [[ -n "$open_solid" ]]; then
    test -s "$open_solid/LICENSE.open-shacccg"
    cp "$open_solid/LICENSE.open-shacccg" "$stage/licenses/open-shacccg-LICENSE"
    python3 "$here/../tools/prepare-open-solid.py" "$open_solid" "$build/open_solid.inc"
fi
python3 "$here/../tools/trophy_pack.py" "$stage"
version=$(python3 "$here/../tools/vita_package.py" "$stage" "$build")
flags=(-DCC_PACK_VERSION=\"$version\" -I"$stage/vita-compact" -DCC_RADICAL -DCC_REQUIRE_CAPUNLOCKER="${CC_REQUIRE_CAPUNLOCKER:-1}" -I"$build" -O2 -fno-short-enums -ffunction-sections -fdata-sections -I"$inc" -I"$common" -I"$stage")
if [[ ${CC_PROFILE:-0} == 1 ]]; then flags+=(-DCC_PROFILE); fi
if [[ -n ${CC_NGUI_TEXTURE_MIB:-} ]]; then
  [[ $CC_NGUI_TEXTURE_MIB =~ ^([89]|1[0-6])$ ]] || { echo "CC_NGUI_TEXTURE_MIB must be 8–16" >&2; exit 1; }
  flags+=(-DCC_NGUI_TEXTURE_MIB="$CC_NGUI_TEXTURE_MIB")
fi
if [[ -n "$open_launch" ]]; then
  flags+=(-DCC_OPEN_LAUNCH_SHADER -I"$open_launch")
  if [[ ${CC_OPEN_NV12:-0} == 1 ]]; then flags+=(-DCC_OPEN_NV12_SHADER); fi
  arm-vita-eabi-gcc "${flags[@]}" -c "$here/open_launch_draw.c" -o open_launch_draw.o
  arm-vita-eabi-g++ -std=gnu++17 "${flags[@]}" -c "$here/open_launch_cache.cpp" -o open_launch_cache.o
fi
if [[ ${CC_OPEN_TERRAIN:-0} == 1 && -z ${CC_OPEN_NGUI_INPUTS:-} ]]; then
  echo "CC_OPEN_TERRAIN=1 requires CC_OPEN_NGUI_INPUTS" >&2
  exit 1
fi
if [[ -n ${CC_OPEN_NGUI_INPUTS:-} ]]; then
  ngui=$(realpath "$CC_OPEN_NGUI_INPUTS")
  python3 "$here/../tests/shader_portability/ngui_tint/embed_gxp.py" "$ngui" open_ngui_pair.inc
  flags+=(-DCC_OPEN_NGUI_SHADER)
  arm-vita-eabi-gcc "${flags[@]}" -c "$here/open_ngui.c" -o open_ngui.o
  if [[ ${CC_OPEN_TERRAIN:-0} == 1 ]]; then
    flags+=(-DCC_OPEN_TERRAIN_SHADER)
    arm-vita-eabi-gcc "${flags[@]}" -c "$here/open_terrain.c" -o open_terrain.o
  fi
fi
if [[ -n "$open_solid" ]]; then
    flags+=(-DCC_OPEN_SOLID_SHADER)
    arm-vita-eabi-gcc "${flags[@]}" -c "$here/open_solid_draw.c" -o open_solid_draw.o
fi
for file in "$here/check_data.c" "$here/intro.c" "$here/trophies.c" "$here/profile.c" "$common/debugScreen.c" "$here/main.c" "$here/name_input.c" "$here/frontend.c" "$here/runtime.c" "$here/menu_assets.c" "$here/graphics.c" "$here/audio.c" "$here/font.c"; do
  arm-vita-eabi-gcc "${flags[@]}" -c "$file" -o "$(basename "$file").o"
done
for unit in latch input/input core/log; do
  arm-vita-eabi-g++ -D_GNU_SOURCE -std=gnu++20 -O2 -ffunction-sections -fdata-sections -fno-short-enums -I"$here/../hybrid" -c "$here/../hybrid/$unit.cpp" -o "$(basename "$unit").o"
done
if [[ -f "$stage/plugin/cache-vita.o" && "$stage/plugin/cache-vita.o" -nt "$stage/plugin/translated.c" && "$stage/plugin/cache-vita.o" -nt "$stage/plugin/exports.h" && "$stage/plugin/cache-vita.o" -nt "$here/../plugin/machine.h" ]];then cp "$stage/plugin/cache-vita.o" plugin.o; else arm-vita-eabi-gcc -w -O1 -ffp-contract=off -fno-short-enums -I"$here/../plugin" -c "$stage/plugin/translated.c" -o plugin.o; cp plugin.o "$stage/plugin/cache-vita.o"; fi
wraps=()
if [[ ${CC_PROFILE:-0} == 1 ]]; then wraps+=(-Wl,--wrap=fread); fi
for fn in open fopen stat lstat access mkdir rmdir unlink remove rename opendir chdir chmod truncate utime utimes realpath getcwd mono_threads_state_poll; do
  wraps+=("-Wl,--wrap=$fn")
done
arm-vita-eabi-g++ -Wl,-q,-z,nocopyreloc,--no-enum-size-warning,--gc-sections,--defsym,__sce_headroom=0x10000 \
  "${wraps[@]}" *.o "${open_launch_lib[@]}" -L"$tc/lib" -Wl,--start-group -lvitanative -lvita-sampler -lmonosgen-2.0 -lvitashim \
  -lkubridge_stub_weak -lSceKernelDmacMgr_stub -lSceLibKernel_stub -lSceKernelThreadMgr_stub \
  -lSceSysmodule_stub -lSceAppMgr_stub -lSceRtc_stub -lSceDisplay_stub -lSceCtrl_stub -lSceTouch_stub \
  -lvitaGL -lvitashark -lSceShaccCgExt -lmathneon -lSceShaccCg_stub -lSceGxm_stub -lSceCommonDialog_stub -lSceSysmem_stub -lSceKernelModulemgr_stub -lSceAppUtil_stub -lSceNpTrophy_stub -lSceAvPlayer_stub -lSceAudio_stub -ltaihen_stub -lScePgf_stub -lScePower_stub -lcurl -lmbedtls -lmbedx509 -lmbedcrypto -lzstd -lSceNet_stub -lSceNetCtl_stub -lz -lpthread -lm -lc -lstdc++ -Wl,--end-group -o player.elf
cp player.elf "$stage/player.elf"
vita-elf-create -s player.elf player.velf
vita-make-fself -c player.velf "$stage/eboot.bin"
vita-mksfoex -s TITLE_ID=CHOC00001 -s APP_VER="$version" -d ATTRIBUTE2=12 "Plague Inc : Evolved" "$stage/sce_sys/param.sfo"
python3 "$here/../tools/vita_package.py" "$stage" "$build" --pack "$vpk" "$data_zip"
