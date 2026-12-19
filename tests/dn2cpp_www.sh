#!/usr/bin/env bash
# Compare the actual pinned Unity implementation and the AOT input copy.
set -euo pipefail
export DOTNET_CLI_TELEMETRY_OPTOUT=1
here=$(cd "$(dirname "$0")/.." && pwd)
original=$(realpath "${1:?original PC Managed directory}")
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
dll=UnityEngine.UnityWebRequestModule.dll
bash "$here/tools/dn2cpp-www-reference.sh" "$original/$dll" "$tmp/$dll"
bash "$here/tools/dn2cpp-host-csc.sh" "$tmp/fixture.dll" "$here/tests/dn2cpp_www.cs"
dotnet "$tmp/fixture.dll" "$original/$dll" "$original" > "$tmp/original.txt"
dotnet "$tmp/fixture.dll" "$tmp/$dll" "$original" > "$tmp/patched.txt"
diff -u "$tmp/original.txt" "$tmp/patched.txt"
test "$(wc -l < "$tmp/patched.txt")" -eq 44
grep -qx True "$tmp/patched.txt"
grep -qx False "$tmp/patched.txt"
grep -qx System.ArgumentException "$tmp/patched.txt"
echo "PASS 44 original/normalized Unity form classification cases"
