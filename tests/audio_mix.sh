#!/usr/bin/env bash
# Compare the optimized helpers with the original arithmetic, without assets.
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
"${CC:-cc}" -std=c11 -O2 -Wall -Wextra -Werror "$here/tests/audio/mix.c" -o "$build/mix"
"$build/mix"
