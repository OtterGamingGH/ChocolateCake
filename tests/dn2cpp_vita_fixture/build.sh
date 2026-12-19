#!/usr/bin/env bash
# Synthetic fixture only: no game data, native Steamworks or Sony shader module.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
radical=$(realpath "${1:?pinned Radical source checkout}")
dn2cpp=$(realpath "${2:?matching patched dn2cpp checkout}")
out=$(realpath -m "${3:?fresh fixture output directory}")
: "${VITASDK:?Set VITASDK}"
export PATH="$VITASDK/bin:$PATH"
mkdir "$out"
mkdir "$out/Managed"
mcs -out:"$out/Managed/Player.exe" "$here/Fixture.cs"
env -u PC_DATA bash "$here/../../tools/dn2cpp.sh" "$out" "$out/measure" measure
env -u PC_DATA bash "$here/../../tools/dn2cpp.sh" "$out" "$out/emitted" emit
entry=$(sed -nE 's/^int32_t (CakeSmoke_Main_m[0-9]+)\(\);$/\1/p' "$out/emitted/generated.h")
[[ $entry =~ ^CakeSmoke_Main_m[0-9]+$ ]]
cmake -S "$here" -B "$out/build" -G Ninja -DCMAKE_BUILD_TYPE=Release \
    -DDN2CPP_ROOT="$dn2cpp" -DDN2CPP_VITA_CMAKE="$radical/runtime/dn2cpp/dn2cpp_vita.cmake" \
    -DGENERATED="$out/emitted" -DCC_AOT_ENTRY="$entry" -DRADICAL_DN2CPP_OPT=-O1
cmake --build "$out/build" --parallel "${JOBS:-4}"
