#!/usr/bin/env bash
# Real native analogue; does not load Steam, game data, or shader modules.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
radical=$(realpath "${1:?pinned Radical source checkout}")
dn2cpp=$(realpath "${2:?matching patched dn2cpp checkout}")
out=$(realpath -m "${3:?fresh fixture output directory}")
: "${RADICAL_DN2CPP:?set path to patched compiler DLL}"
: "${VITASDK:?set VitaSDK path}"
cli=$(realpath "$RADICAL_DN2CPP")
export PATH="$VITASDK/bin:$PATH"
mkdir "$out"
cd "$out"
bash "$here/../../tools/dn2cpp-host-csc.sh" "$out/Fixture.dll" "$here/Fixture.cs"
bash "$here/../../tools/dn2cpp-host-csc.sh" "$out/Negative.dll" "$here/Negative.cs"
cc -std=c11 -O2 -Wall -Wextra -Werror -fPIC -shared "$here/sample.c" -o libugc_fixture.so
LD_LIBRARY_PATH="$out${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}" dotnet Fixture.dll
echo 'CoreCLR worked against the real C fixture.'
status=0
dotnet "$cli" Negative.dll --no-ildiet --no-root-all --measure -o negative > negative.log 2>&1 || status=$?
# The raw CLI can return 0 after writing the audit; the rows, not process status, are the gate.
[[ $status == 0 || $status == 3 ]]
[[ $(wc -l < negative/s0-gaps.tsv) == 2 ]]
grep -E 'Negative\.CheckWidth.*UnmanagedType\.I2' negative/s0-gaps.tsv
grep -E 'Negative\.CheckLayout.*not marshallable' negative/s0-gaps.tsv
dotnet "$cli" Fixture.dll --no-ildiet --no-root-all --direct-pinvoke '*' -o emitted
entry=$(sed -nE 's/^int32_t (UgcLayoutFixture_Main_m[0-9]+)\(\);$/\1/p' emitted/generated.h)
[[ $entry =~ ^UgcLayoutFixture_Main_m[0-9]+$ ]]
cmake -S "$here" -B "$out/build" -G Ninja -DCMAKE_BUILD_TYPE=Release \
    -DDN2CPP_ROOT="$dn2cpp" -DDN2CPP_VITA_CMAKE="$radical/runtime/dn2cpp/dn2cpp_vita.cmake" \
    -DGENERATED="$out/emitted" -DCC_AOT_ENTRY="$entry" -DRADICAL_DN2CPP_OPT=-O1
cmake --build "$out/build" --parallel "${JOBS:-4}"
