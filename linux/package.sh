#!/bin/bash
# package.sh STAGE ORIGINAL_DATA NEW_DIRECTORY [MONO_PREFIX]
set -euo pipefail
stage=$(realpath "$1")
data=$(realpath "$2")
out=$(realpath -m "$3")
prefix=${4:-$(pkg-config --variable=prefix monosgen-2)}
here=$(cd "$(dirname "$0")" && pwd)
mkdir "$out"
mkdir -p "$out"/{lib/mono/4.5,etc,data}
cp -r "$stage"/{sce_sys,Managed,licenses} "$out/"
cp "$stage"/{bindings.tsv,level0.bin,texts.bin,texts.tsv,countries.id,countries.txt,rear.rgba} "$out/data/"
rm -f "$out/sce_sys/media/intro.mp4"
cp "$here"/{run.sh,wine-reference.sh,music_probe.py,menu_probe.py,setup_probe.py,README.md} "$out/"
chmod +x "$out/run.sh" "$out/wine-reference.sh"
cp "$here/../hybrid/LICENSE" "$out/licenses/Radical-LICENSE"
cp -L "$prefix"/lib/{libmonosgen-2.0.so.1,libmono-native.so,libmono-native.so.0,libmono-btls-shared.so} "$out/lib/"
cp -L "$prefix"/lib/mono/4.5/*.dll "$out/lib/mono/4.5/"
cfg="$prefix/etc"
if [[ ! -d "$cfg/mono" ]];then cfg=/etc;fi
cp -r "$cfg/mono" "$out/etc/"
cp "$prefix/share/doc/mono-runtime/copyright" "$out/licenses/Debian-Mono"
python3 "$here/compact.py" "$stage" "$data" "$out"
bash "$here/build.sh" "$stage" "$out"
