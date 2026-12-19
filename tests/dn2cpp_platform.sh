#!/usr/bin/env bash
# Inspect original and AOT-only staged assemblies; does not launch Steam.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
source_dir=$(realpath "${1:?original bound stage containing Managed/}")
dest_dir=$(realpath "${2:?prepared AOT stage containing Managed/}")
: "${CECIL:?set CECIL to Mono.Cecil 0.11.x DLL}"
CECIL=$(realpath "$CECIL")
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
mcs -r:"$CECIL" -out:"$tmp/inspect.exe" "$here/dn2cpp_platform.cs"
MONO_PATH="$(dirname "$CECIL"):${MONO_PATH:-}" mono "$tmp/inspect.exe" \
    "$source_dir/Managed/Assembly-CSharp.dll" "$dest_dir/Managed/Assembly-CSharp.dll"
