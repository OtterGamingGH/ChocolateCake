#!/usr/bin/env bash
# Package the existing AOT launcher, never alter the source stage.
set -euo pipefail
: "${VITASDK:?Set the pinned VitaSDK prefix}"
export PATH="$VITASDK/bin:$PATH"
repo=$(realpath "${1:?ChocolateCake source tree}")
build=$(realpath "${2:?configured and fully built Vita AOT directory}")
input_stage=$(realpath "${3:?the exact stage used to configure that build}")
out=$(realpath -m "${4:?fresh output directory}")
elf="$build/cake-aot-vita"
if [[ ! -s $elf || ! -s "$build/cc_data_list.h" ]]; then echo 'Missing linked ARM executable or its verified stage header.' >&2; exit 1;fi
mkdir "$out"
mkdir "$out/stage" "$out/pack-verify"
cp -a --reflink=auto "$input_stage/." "$out/stage/"
if grep -Eq '^CC_OPEN_LAUNCH_INPUTS:[^=]+=.' "$build/CMakeCache.txt"; then
    test -s "$out/stage/licenses/open-shacccg-LICENSE" || {
        echo 'AOT linked optional open-shacccg: its notice must already be in the matched source stage.' >&2; exit 1;
    }
fi
version=$(python3 "$repo/tools/vita_package.py" "$out/stage" "$out/pack-verify")
if ! cmp -s "$out/pack-verify/cc_data_list.h" "$build/cc_data_list.h"; then
    echo 'Original build stage no longer matches the executable: reconfigure and relink against the intended inputs.' >&2
    exit 1
fi
arm-vita-eabi-readelf -h -l -A "$elf" > "$out/arm-layout.txt"
grep -Eq 'Machine:[[:space:]]+ARM' "$out/arm-layout.txt"
arm-vita-eabi-nm -C "$elf" | awk '$0 ~ / T Player_Main_m[0-9]+\(/ || $NF == "cc_vm_execute" || $0 ~ /mono_jit_(exec|init_version)/' > "$out/entry-symbols.txt"
grep -Eq ' T Player_Main_m[0-9]+\(' "$out/entry-symbols.txt"
grep -Eq ' T cc_vm_execute$' "$out/entry-symbols.txt"
if grep -Eq 'mono_jit_' "$out/entry-symbols.txt"; then echo 'Mono entrypoint found in AOT binary.' >&2;exit 1;fi
if ! LC_ALL=C grep -aFq 'ux0:data/ChocolateCake/AOT' "$elf"; then
    echo 'Refusing experimental delivery without the separate Vita AOT profile path.' >&2
    exit 1
fi
vita-elf-create -s "$elf" "$out/player-aot.velf"
vita-make-fself -c "$out/player-aot.velf" "$out/stage/eboot.bin"
vita-mksfoex -s TITLE_ID=CHOC00001 -s APP_VER="$version" -d ATTRIBUTE2=12 'Plague Inc : Evolved' "$out/stage/sce_sys/param.sfo"
python3 "$repo/tools/vita_package.py" "$out/stage" "$out/pack-verify" --pack \
    "$out/ChocolateCake-v2-aot-startup-test.vpk" "$out/ChocolateCake-v2-aot-startup-test-data.zip"
# The PAL adapts upstream MIT code. Include its notice in the launcher ZIP
# without changing the existing matched external-data manifest.
python3 - "$out/ChocolateCake-v2-aot-startup-test.vpk" "$repo/vita/dn2cpp-PAL-LICENSE" <<'PYLICENSE'
import sys, zipfile
from pathlib import Path
vpk,notice=map(Path,sys.argv[1:]); item="LICENSE-DN2CPP-PAL.txt"
with zipfile.ZipFile(vpk,"a",compression=zipfile.ZIP_DEFLATED) as z:
    assert item not in z.namelist()
    z.write(notice,item)
with zipfile.ZipFile(vpk) as z:
    assert z.testzip() is None and z.read(item)==notice.read_bytes()
PYLICENSE
cp "$repo/vita/dn2cpp-PAL-LICENSE" "$out/LICENSE-DN2CPP-PAL.txt"
(cd "$out"; sha256sum ./*.vpk ./*-data.zip > SHA256SUMS)
