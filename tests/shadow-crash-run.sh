#!/bin/bash
# STAGE PACKED-LINUX-DIRECTORY [mcs compiler]. Use disposable profiles only.
set -euo pipefail
where=$(cd "$(dirname "$0")" && pwd)
stage=$(realpath "$1")
probe=$(realpath "$2")
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir -p "$work/Managed" "$work/ux0:data/Evolved"
ln -s "$stage"/Managed/*.dll "$work/Managed/"
ln -s "$probe/Evolved"/{Content,Runtime} "$work/ux0:data/Evolved/"
refs=()
for a in UnityEngine.CoreModule netstandard Assembly-CSharp ChocolateCake; do refs+=("-r:$stage/Managed/$a.dll"); done
shift 2
if [[ $# == 0 ]];then set -- mcs;fi
"$@" "${refs[@]}" -out:"$work/Managed/ShadowFort.exe" "$where/shadow_fort.cs"
export LD_LIBRARY_PATH="$probe/lib" MONO_PATH="$probe/lib/mono/4.5" MONO_CFG_DIR="$probe/etc"
export SDL_VIDEODRIVER=offscreen SDL_AUDIODRIVER=dummy LIBGL_ALWAYS_SOFTWARE=1 CC_PROFILE_NO_CAPTURES=1
cd "$work"
trace=$(printf '.%.0s' {1..1000})
# The low-level harness (unlike the front-end Player.exe) deliberately does
# not instantiate the menu, so the trace wrapper's prefab assertion returns
# status 1 even when managed code reports success. Assert on the managed exit
# result and both gameplay milestones instead of ignoring real failures.
timeout 70 "$probe/player" "$probe/lib" "$probe/etc" "$work/Managed/ShadowFort.exe" --trace "$trace" > "$work/shadow.log" 2>&1 || {
    code=$?
    [[ $code == 1 ]] || { cat "$work/shadow.log"; exit "$code"; }
}
if ! grep -Fxq 'Trace captures=0 result=0' "$work/shadow.log" ||
   ! grep -E '^Passed (live Templar drone attack|legacy fort anchor recovery)' "$work/shadow.log"; then
    tail -65 "$work/shadow.log"; exit 1
fi
[[ "$(grep -c '^Passed ' "$work/shadow.log")" == 2 ]]
