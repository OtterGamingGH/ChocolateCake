#!/usr/bin/env bash
# Copy the bound Mono stage to a new experimental workspace before rewriting.
set -euo pipefail
stage=$(realpath "${1:?original stage containing Managed/}")
dest=$(realpath -m "${2:?new experimental stage directory}")
: "${CECIL:?path to Mono.Cecil 0.11 DLL}"
here=$(cd "$(dirname "$0")" && pwd)
[[ -f $stage/Managed/Player.exe && -f $stage/Managed/Assembly-CSharp.dll && ! -e $dest ]]
build=$(mktemp -d)
trap 'rm -rf -- "$build"' EXIT
mcs -r:"$CECIL" -out:"$build/Dn2cppPlatform.exe" "$here/Dn2cppPlatform.cs"
MONO_PATH="$(dirname "$CECIL"):${MONO_PATH:-}" mono "$build/Dn2cppPlatform.exe" \
    "$stage/Managed/Assembly-CSharp.dll" "$build/Assembly-CSharp.dll"
mkdir -p "$dest/Managed"
cp -a -- "$stage/Managed/." "$dest/Managed/"
cp -- "$build/Assembly-CSharp.dll" "$dest/Managed/Assembly-CSharp.dll"
