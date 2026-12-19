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
bash "$here/dn2cpp-host-csc.sh" "$build/Dn2cppPlatform.dll" -r:"$CECIL" "$here/Dn2cppPlatform.cs"
cp -- "$CECIL" "$build/Mono.Cecil.dll"
dotnet "$build/Dn2cppPlatform.dll" "$stage/Managed/Assembly-CSharp.dll" "$build/Assembly-CSharp.dll"
mkdir -p "$dest/Managed"
cp -a -- "$stage/Managed/." "$dest/Managed/"
cp -- "$build/Assembly-CSharp.dll" "$dest/Managed/Assembly-CSharp.dll"
