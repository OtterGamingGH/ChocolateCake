#!/usr/bin/env bash
# Host-only synthetic fixture. Does not use any SDK, game data, or Sony module.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
if (($# != 2)); then echo "Usage: $0 pinned-open-shacccg /path/to/empty-output-directory" >&2; exit 2; fi
repo=$(realpath "$1")
out=$(realpath -m "$2")
test -d "$repo/src"
test "$(git -C "$repo" rev-parse HEAD)" = '26da8ebc44717147d002c60d4a80cd6604aace7f'
test -z "$(git -C "$repo" status --porcelain --untracked-files=no)"
mkdir "$out"
mkdir "$out/obj"
${SPIRV_AS:-spirv-as} --target-env spv1.0 "$here/textured-ui.vert.spvasm" -o "$out/texture.vert.spv"
${SPIRV_VAL:-spirv-val} --target-env spv1.0 "$out/texture.vert.spv"
${GLSLANG:-glslangValidator} -V --target-env vulkan1.0 -S frag "$here/approx-ui.frag" -o "$out/texture.frag.spv"
${SPIRV_VAL:-spirv-val} --target-env vulkan1.0 "$out/texture.frag.spv"
cxx=${CXX:-c++}
# Upstream's shader_profiles.cpp uses std::array without an explicit include.
export cxx repo out
find "$repo/src" -name '*.cpp' -print0 | xargs -0 -P "${JOBS:-2}" -I{} sh -c '
    localpath=${1#"$repo/src/"}
    artifact=$(printf "%s" "$localpath" | tr / _)
    "$cxx" -include array -std=c++17 -O1 -I"$repo/include" -I"$repo/src" -c "$1" -o "$out/obj/$artifact.o"
' sh {}
"${AR:-ar}" rcs "$out/libopenshacccg.a" "$out"/obj/*.o
"$cxx" -std=c++17 -O1 -I"$repo/include" -I"$repo/src" "-DOPENSHACCG_SOURCE_DIR=\"$repo\"" "$repo"/tests/test*.cpp "$out/libopenshacccg.a" -o "$out/compiler-tests"
"$out/compiler-tests"
"$cxx" -std=c++17 -Wall -Wextra -Werror -I"$repo/include" "$here/compile.cpp" "$out/libopenshacccg.a" -o "$out/fixture-compile"
"$out/fixture-compile" vertex "$out/texture.vert.spv" "$out/texture.vert.gxp"
"$out/fixture-compile" fragment "$out/texture.frag.spv" "$out/texture.frag.gxp"
for gxp in "$out"/*gxp; do python3 "$repo/tools/gxp_info.py" "$gxp"; done
(cd "$out"; sha256sum ./*.gxp)
