#!/usr/bin/env bash
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
"${CC:-cc}" -std=c99 -O2 -Wall -Wextra -Werror -I"$here/vita" "$here/tests/profile_samples.c" -o "$build/profile"
"$build/profile"
