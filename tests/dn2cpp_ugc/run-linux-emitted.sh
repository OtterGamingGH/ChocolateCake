#!/usr/bin/env bash
# Run emitted code on Linux against the native analogue and pinned Radical bridge.
set -euo pipefail
radical=$(realpath "${1:?pinned Radical source checkout}")
dn2cpp=$(realpath "${2:?matching dn2cpp checkout}")
fixture=$(realpath "${3:?output directory from build.sh}")
work=$(realpath -m "${4:?fresh Linux runner build directory}")
bridge="$radical/runtime/dn2cpp"
[[ -f "$fixture/libugc_fixture.so" ]]
mkdir "$work"
mkdir "$work/emitted"
cp -a "$fixture/emitted/." "$work/emitted/"
ln -s "$radical/runtime/core" "$work/core"
cp "$bridge"/{dn2cpp_radical.h,win32_shim_logic.h} "$work/emitted/"
cp "$bridge/dn2cpp_radical.cpp" "$work/emitted/generated_radical_bridge.cpp"
entry=$(sed -nE 's/^int32_t (UgcLayoutFixture_Main_m[0-9]+)\(\);$/\1/p' "$work/emitted/generated.h")
[[ $entry =~ ^UgcLayoutFixture_Main_m[0-9]+$ ]]
cat > "$work/emitted/generated_fixture_main.cpp" <<CPP
#include "generated.h"
extern "C" int il2cpp_init(const char*);
int main(){return il2cpp_init("ChocolateCakeUgcFixture") ? $entry() : 99;}
CPP
# The bridge uses the GC_timeval_s API supplied by the already-vendored
# upstream GC. This is a standalone diagnostic, not a release GC change.
cmake -S "$dn2cpp/runtime" -B "$work/build" -G Ninja \
    -DDN2CPP_APP_DIR="$work/emitted" -DDN2CPP_APP_NAME=ugc-layout \
    -DDN2CPP_APP_LINK_FLAGS="-L$fixture" -DDN2CPP_GC_BACKEND=upstream \
    -DDN2CPP_USE_ZLIB=OFF -DDN2CPP_USE_BROTLI=OFF -DDN2CPP_USE_ZSTD=OFF \
    -DDN2CPP_USE_CURL=OFF -DDN2CPP_USE_HIGHWAY=OFF
cmake --build "$work/build" --parallel "${JOBS:-4}"
LD_LIBRARY_PATH="$fixture${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" "$work/build/ugc-layout"
echo 'DN2CPP_LINUX_FIXTURE_PASS'
