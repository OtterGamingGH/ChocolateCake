#!/usr/bin/env bash
# Prepare an AOT-only copy of Managed; never edit the input or release pack.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
source_dir=$(realpath "${1:?original Managed directory}")
target=$(realpath -m "${2:?fresh AOT reference directory}")
: "${CECIL:?set CECIL to Mono.Cecil 0.11.x DLL}"
CECIL=$(realpath "$CECIL")
if [[ -e "$target" || "$target/" == "$source_dir/"* ]]; then
    echo "Choose a fresh output directory outside the original Managed tree" >&2
    exit 1
fi
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
bash "$here/dn2cpp-host-csc.sh" "$tmp/Dn2CppZipReference.dll" -r:"$CECIL" "$here/Dn2CppZipReference.cs"
cp -- "$CECIL" "$tmp/Mono.Cecil.dll"
dotnet "$tmp/Dn2CppZipReference.dll" "$source_dir/ICSharpCode.SharpZipLib.dll" "$tmp/ICSharpCode.SharpZipLib.dll"
mkdir -- "$target"
# Copy rather than symlink so dn2cpp sees consistent assembly paths.
for f in "$source_dir"/*; do
    if [[ -f "$f" && ${f##*/} != ICSharpCode.SharpZipLib.dll ]]; then cp -- "$f" "$target/"; fi
done
cp -- "$tmp/ICSharpCode.SharpZipLib.dll" "$target/"
