#!/usr/bin/env bash
# Local archive regression using the actual installer, without HTTP or game assets
# beyond the user's matching SharpZipLib input.
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
source_dir=$(realpath "${1:?original Managed directory}")
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
bash "$here/tools/dn2cpp-zip-reference.sh" "$source_dir" "$tmp/Managed"
bash "$here/tools/dn2cpp-host-csc.sh" "$tmp/fixture.dll" -r:"$tmp/Managed/ICSharpCode.SharpZipLib.dll" \
    "$here/tests/dn2cpp_zip.cs" "$here/runtime/ScenarioArchive.cs" "$here/runtime/LocalScenarios.cs"
cp -- "$tmp/Managed/ICSharpCode.SharpZipLib.dll" "$tmp/"
dotnet "$tmp/fixture.dll" "$tmp/Scenarios"
