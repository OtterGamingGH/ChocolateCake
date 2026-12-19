#!/usr/bin/env bash
# Compile the production behaviour scheduler against minimal Unity identity stubs.
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
"${MCS:-mcs}" -out:"$build/ui_lifecycle.exe" "$here/runtime/Behaviours.cs" "$here/runtime/Visibility.cs" "$here/tests/ui_lifecycle.cs"
"${MONO:-mono}" "$build/ui_lifecycle.exe"
