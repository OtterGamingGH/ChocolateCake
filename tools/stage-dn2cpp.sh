#!/usr/bin/env bash
# Prepare an opt-in experimental AOT reference stage. Do not package it with Mono.
set -euo pipefail
stage=$(realpath "${1:?original stage containing Managed/}")
dest=$(realpath -m "${2:?fresh AOT stage output}")
if [[ -e "$dest" || "$dest/" == "$stage/"* ]]; then
    echo "Choose a fresh output directory outside the original stage" >&2
    exit 1
fi
here=$(cd "$(dirname "$0")" && pwd)
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
bash "$here/stage-dn2cpp-platform.sh" "$stage" "$scratch/platform"
bash "$here/dn2cpp-zip-reference.sh" "$scratch/platform/Managed" "$scratch/Managed"
if [[ -n ${PC_DATA:-} ]]; then
    bash "$here/dn2cpp-www-reference.sh" "$PC_DATA/Managed/UnityEngine.UnityWebRequestModule.dll" \
        "$scratch/Managed/UnityEngine.UnityWebRequestModule.dll"
fi
bash "$here/dn2cpp-host-csc.sh" "$scratch/AotPreserve.dll" -r:"$CECIL" "$here/AotPreserve.cs"
cp -- "$CECIL" "$scratch/Mono.Cecil.dll"
dotnet "$scratch/AotPreserve.dll" "$scratch/Managed/Assembly-CSharp.dll" \
    "$scratch/aot-preserve.txt" "$scratch/XmlMetadata.cs" "$scratch/Assembly-CSharp.aot.dll"
mv -- "$scratch/Assembly-CSharp.aot.dll" "$scratch/Managed/Assembly-CSharp.dll"
bash "$here/dn2cpp-host-csc.sh" "$scratch/ChocolateCake.AotXmlMetadata.dll" -target:library "$scratch/XmlMetadata.cs"
mv -- "$scratch/ChocolateCake.AotXmlMetadata.dll" "$scratch/Managed/"
mkdir -- "$dest"
mv -- "$scratch/aot-preserve.txt" "$dest/"
mv -- "$scratch/Managed" "$dest/"
