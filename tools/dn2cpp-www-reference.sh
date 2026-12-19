#!/usr/bin/env bash
# Produce only a disposable AOT reference; no original module is modified.
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1
here=$(cd "$(dirname "$0")" && pwd)
source_file=$(realpath "${1:?original UnityEngine.UnityWebRequestModule.dll}")
dest=$(realpath -m "${2:?fresh AOT reference file}")
: "${CECIL:?set CECIL to Mono.Cecil 0.11.x DLL}"
CECIL=$(realpath "$CECIL")
if [[ -e "$dest" ]]; then echo "Choose a fresh output file" >&2; exit 1;fi
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
bash "$here/dn2cpp-host-csc.sh" "$tmp/Dn2cppWwwReference.dll" -r:"$CECIL" "$here/Dn2cppWwwReference.cs"
cp -- "$CECIL" "$tmp/Mono.Cecil.dll"
dotnet "$tmp/Dn2cppWwwReference.dll" "$source_file" "$dest"
