#!/usr/bin/env bash
# Internal first-install recipe. Use only a trusted matching source checkout.
set -euo pipefail
data=$(realpath "${1:?PC PlagueIncEvolved_Data}")
tc=$(realpath "${2:?matching Vita toolchain}")
shark=$(realpath "${3:?vitaShaRK license}")
stage="${4:?fresh local stage}"
plan="${5:?fresh plan path}"
cecil=$(realpath "${6:?Mono.Cecil.dll}")
repo=$(cd "$(dirname "$0")/../.." && pwd)
export CECIL="$cecil"
[[ -s $CECIL && -s $shark && -d $tc/mono/etc && -d $tc/mono/lib &&
    -s $tc/licenses/Mono-LICENSE && -s $tc/licenses/vitaGL-COPYING ]]
for cmd in python3 mono mcs ffmpeg sha256sum; do
    command -v "$cmd" >/dev/null || { echo "Missing build dependency: $cmd" >&2; exit 1; }
done
bash "$repo/tools/stage.sh" "$data" "$stage"
mkdir "$stage/licenses"
cp "$repo/vita/"{certifi-LICENSE,curl-COPYING,mbedtls-LICENSE,zstd-LICENSE} "$stage/licenses/"
cp "$shark" "$stage/licenses/vitaShaRK-LICENSE"
cp "$tc/licenses/"vitaGL-* "$tc/licenses/Mono-LICENSE" "$stage/licenses/"
cp "$repo/hybrid/LICENSE" "$stage/licenses/Radical-LICENSE"
sed -n '/^This software is available under 2 licenses/,/^\*\//p' "$repo/vita/vendor/stb_truetype.h" |
    sed '$d' > "$stage/licenses/stb_truetype.txt"
cp "$repo/vita/mozilla.pem" "$stage/sce_sys/media/"
cp -r "$tc/mono/lib" "$tc/mono/etc" "$stage/"
python3 "$repo/tools/cakepatch/install_plan.py" "$stage" "$plan"
