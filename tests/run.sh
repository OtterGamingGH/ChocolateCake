#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
stage=$(realpath "$1")
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
for unit in latch input/input core/log; do
    c++ -std=c++20 -O2 -ffunction-sections -fdata-sections -I"$here/hybrid" -c "$here/hybrid/$unit.cpp" -o "$build/$(basename "$unit").o"
done
cc -DCC_RADICAL -Wl,--gc-sections "$build"/*.o "$here/tests/host.c" "$here/vita/runtime.c" "$here/vita/ngui_draw.c" "$here/vita/font.c" "$stage/plugin/translated.c" -I"$here/plugin" -w -ffp-contract=off -lm $(pkg-config --cflags --libs monosgen-2) -lstdc++ -o "$build/host"
mkdir "$build/data"
for item in bindings.tsv level0.bin texts.bin texts.tsv countries.id countries.txt rear.rgba; do
    ln -s "$stage/$item" "$build/data/$item"
done
ln -s "$stage/sce_sys/media/routes.bin" "$build/data/routes.bin"
ln -s "$stage/sce_sys/media" "$build/data/media"
# Only the disposable test profile has ATP Boost before the first victory.
echo bonus_dna >"$build/data/genes.cfg"
expect=()
if [ "$#" -gt 1 ]; then
    ln -s "$(realpath "$2")" "$build/data/PlagueIncEvolved_Data"
    expect=(--expect-prefab)
fi
mono_prefix=$(pkg-config --variable=prefix monosgen-2)
if [[ ${CC_CAMPAIGN_ONLY:-0} != 1 ]]; then
    "$build/host" "$mono_prefix" "$stage/Managed/Player.exe" "$build/data" "$stage/sce_sys/frontend/ngui.bin" "${expect[@]}"

    grep -qx bonus_dna "$build/data/CGSGene-BACTERIA"
    grep -qx PAX-12A "$build/data/CGSName-lastBACTERIA"
fi
mkdir "$build/Managed"
for dll in "$stage/Managed/"*.dll; do
    ln -s "$dll" "$build/Managed/"
done
refs=()
for name in UnityEngine.CoreModule netstandard Assembly-CSharp ChocolateCake; do
    refs+=("-r:$stage/Managed/$name.dll")
done
mcs "${refs[@]}" -out:"$build/Managed/CampaignTest.exe" "$here/tests/campaign.cs"
"$build/host" "$mono_prefix" "$build/Managed/CampaignTest.exe" "$build/data" "${CAMPAIGN_TEST_SEED:-23711}" --campaign
mcs "${refs[@]}" -out:"$build/Managed/XenolithTest.exe" "$here/tests/xenolith.cs"
"$build/host" "$mono_prefix" "$build/Managed/XenolithTest.exe" "$build/data" 23711 --campaign
mcs "${refs[@]}" -out:"$build/Managed/NecroaArrivalTest.exe" "$here/tests/necroa_arrival.cs"
"$build/host" "$mono_prefix" "$build/Managed/NecroaArrivalTest.exe" "$build/data" 12345 --campaign
mcs "${refs[@]}" -out:"$build/Managed/SaveSlotsTest.exe" "$here/tests/save_slots.cs" "$here/player/CampaignSave.cs"
mono "$build/Managed/SaveSlotsTest.exe" "$build/data"
