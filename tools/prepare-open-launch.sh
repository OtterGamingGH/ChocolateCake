#!/usr/bin/env bash
# Reproducible, source-only preparation. No Sony shader API module is used.
set -euo pipefail
: "${VITASDK:?Set VitaSDK prefix}"
export PATH="$VITASDK/bin:$PATH"
repo=$(cd "$(dirname "$0")/.." && pwd)
open=$(realpath "${1:?clean pinned open-shacccg checkout}")
out=$(realpath -m "${2:?fresh output directory}")
[[ $(git -C "$open" rev-parse HEAD) == 26da8ebc44717147d002c60d4a80cd6604aace7f ]]
[[ -z $(git -C "$open" status --porcelain --untracked-files=no) ]]
mkdir "$out"
source="$repo/shaders/open-launch"
"${SPIRV_AS:-spirv-as}" --target-env spv1.0 "$source/launch.vert.spvasm" -o "$out/launch.vert.spv"
"${GLSLANG:-glslangValidator}" -V --target-env vulkan1.0 -S frag "$source/launch.frag" -o "$out/launch.frag.spv"
for stage in vert frag; do "${SPIRV_VAL:-spirv-val}" --target-env spv1.0 "$out/launch.$stage.spv"; done
python3 "$repo/tools/open-launch-assets.py" "$out/launch.vert.spv" "$out/launch.frag.spv" "$out/open_launch_spv.inc"
# This pin needs <array> on current GCC. Use source builds with optional external
# frontend dependencies disabled; the runtime only consumes our fixed SPIR-V.
cmake -S "$open" -B "$out/host" -G Ninja -DOPENSHACCG_BUILD_TESTS=OFF -DCMAKE_CXX_FLAGS='-include array' -DCMAKE_BUILD_TYPE=Release
cmake --build "$out/host" --target openshacccg_core --parallel "${JOBS:-4}"
cmake -S "$open" -B "$out/vita" -G Ninja -DCMAKE_TOOLCHAIN_FILE="$VITASDK/share/vita.toolchain.cmake" \
    -DOPENSHACCG_BUILD_VITA_STATIC=ON -DOPENSHACCG_BUILD_TESTS=OFF -DCMAKE_CXX_FLAGS='-include array' -DCMAKE_BUILD_TYPE=Release
cmake --build "$out/vita" --parallel "${JOBS:-4}"
cp "$out/vita/libshacccg.a" "$out/libcc-open-vsc.a"
# Keep direct vsc_compile_spirv only. Remove the compatibility ABI entirely so
# neither vitaGL nor vitaShaRK can accidentally resolve its SDK API to this copy.
arm-vita-eabi-ar d "$out/libcc-open-vsc.a" sce_shacccg.cpp.obj
arm-vita-eabi-nm --defined-only "$out/libcc-open-vsc.a" > "$out/vsc-defined-symbols.txt"
if grep -Eq '\bT sceShaccCg' "$out/vsc-defined-symbols.txt"; then exit 1;fi
cp -a "$open/include/openshacccg" "$out/"
cp "$open/LICENSE" "$out/LICENSE.open-shacccg"
