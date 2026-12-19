#!/usr/bin/env bash
# Build only the replaceable AOT launcher decoder. No game data is used.
set -euo pipefail
here=$(cd "$(dirname "$0")"&&pwd)
src=$(realpath "${1:?FFmpeg n7.1.6 source checkout or corresponding source directory}")
out=$(realpath -m "${2:?fresh output directory}")
sdk=${VITASDK:?Set VITASDK to the matching VitaSDK installation}
inc=${CAKE_CODEC_HEADERS:-"$here/../../vita"}
export PATH="$sdk/bin:$PATH"
commit=bfc1195a2bc9b3d88cd4d1fddfb23193a6ef08ee
if [[ -e "$src/.git" ]];then
    test "$(git -C "$src" rev-parse HEAD)" = "$commit"
else
    test "$(cat "$src/UPSTREAM-COMMIT")" = "$commit"
fi
delta="$here/ffmpeg-enum-output.patch"
if (cd "$src";git apply --check "$delta");then
    (cd "$src";git apply "$delta")
else
    (cd "$src";git apply --reverse --check "$delta")
fi
mkdir "$out"
mkdir "$out/build"
cd "$out/build"
"$src/configure" --arch=arm --cpu=cortex-a9 --target-os=none \
 --cross-prefix=arm-vita-eabi- --enable-cross-compile --disable-autodetect \
 --disable-network --disable-everything --disable-programs --disable-doc \
 --disable-avdevice --disable-avfilter --disable-swscale --disable-postproc \
 --disable-debug --disable-stripping --enable-avformat --enable-avcodec \
 --enable-avutil --enable-swresample --enable-decoder=h264,aac \
 --enable-parser=h264,aac --enable-demuxer=mov --enable-protocol=file \
 --disable-pthreads --extra-cflags='-O2 -mfpu=neon -mfloat-abi=hard -fno-short-enums -ffunction-sections -fdata-sections'
for flag in GPL NONFREE VERSION3 NETWORK;do grep -qx "#define CONFIG_$flag 0" config.h;done
make -j"${JOBS:-3}" libavcodec/libavcodec.a libavformat/libavformat.a \
 libavutil/libavutil.a libswresample/libswresample.a
cd "$out"
arm-vita-eabi-gcc -std=gnu11 -O2 -Wall -Wextra -Werror -fno-short-enums \
 -ffunction-sections -fdata-sections -nostartfiles -I"$src" -I"$out/build" -I"$inc" \
 "$here/movie_decode.c" "$here/codec_module.c" \
 -Wl,-q -Wl,-e,module_start -Wl,--undefined=module_stop -Wl,--gc-sections \
 -Wl,--wrap=malloc,--wrap=calloc,--wrap=realloc,--wrap=memalign,--wrap=free,--wrap=__getreent,--wrap=_malloc_r,--wrap=_calloc_r,--wrap=_realloc_r,--wrap=_memalign_r,--wrap=_free_r \
 -Wl,--start-group "$out/build"/lib*/lib*.a -lm -lz \
 -lSceLibKernel_stub -lSceIofilemgr_stub -lSceSysmem_stub -lSceProcessmgr_stub \
 -lSceKernelThreadMgr_stub -lSceRtc_stub -lSceKernelModulemgr_stub \
 -Wl,--end-group -o codec.elf
vita-elf-create -s -e "$here/codec_module.yml" codec.elf codec.velf
vita-make-fself -c codec.velf open_intro_codec.suprx
sha256sum open_intro_codec.suprx
