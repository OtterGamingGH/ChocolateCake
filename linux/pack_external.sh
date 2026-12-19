#!/bin/bash
# STAGE DESKTOP_MONO_PREFIX NEW_DIRECTORY. Set CC_BUILT_PROBE for a local
# precompiled CC_EXTERNAL_DATA=1 build to avoid recompiling during packaging.
set -euo pipefail
stage=$(realpath "$1")
prefix=$(realpath "$2")
out=$(realpath -m "$3")
here=$(cd "$(dirname "$0")" && pwd)
mkdir "$out"
mkdir "$out"/{lib,licenses}
if [[ -n ${CC_BUILT_PROBE:-} ]]; then
    cp "$CC_BUILT_PROBE"/{cc_data_list.h,player} "$out/"
    python3 "$here/../tools/vita_package.py" "$stage" "$out/lib"
    cmp "$out"/{,lib/}cc_data_list.h
    rm "$out/lib/cc_data_list.h"
else
    CC_EXTERNAL_DATA=1 bash "$here/build.sh" "$stage" "$out"
fi
cp "$here"/{run.sh,wine-reference.sh,music_probe.py,menu_probe.py,setup_probe.py,README.md} "$out/"
chmod +x "$out/run.sh" "$out/wine-reference.sh"
cp -L "$prefix"/lib/{libmonosgen-2.0.so.1,libmono-native.so,libmono-btls-shared.so} "$out/lib/"
ln -s libmono-native.so "$out/lib/libmono-native.so.0"
ln -s ../Evolved/Runtime/lib/mono "$out/lib/mono"
ln -s Evolved/Runtime/etc "$out/etc"
if [[ -f "$prefix/licenses/Debian-Mono" ]]; then
    cp "$prefix/licenses/Debian-Mono" "$out/licenses/"
else
    cp "$prefix/share/doc/mono-runtime/copyright" "$out/licenses/Debian-Mono"
fi
cp "$stage/licenses/"{Radical-LICENSE,stb_truetype.txt,Mono-LICENSE} "$out/licenses/"
# Keep the locally generated optional map art alongside the launcher, not
# inside the shared external data package.
for media in spread-dots.bin world-portrait.rgba; do
    if [[ -f "$stage/sce_sys/media/$media" ]]; then
        install -D -m 0644 "$stage/sce_sys/media/$media" "$out/media/$media"
    fi
done
for rows in file-rows.bin achievements.bin title-sidebar.bin auto-pause.bin official-scenarios.bin; do
    if [[ -f "$stage/sce_sys/frontend/$rows" ]]; then
        install -D -m 0644 "$stage/sce_sys/frontend/$rows" "$out/frontend/$rows"
    fi
done
echo "Extract the matching Vita data ZIP under $out/ before running ./run.sh"
