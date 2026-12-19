#!/usr/bin/env bash
# Standalone renderer fixture; original game files and emulator not required.
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
cc -std=c99 -O2 -Wall -Wextra -Werror "$here/tests/ngui_geometry.c" \
    -l:libEGL.so.1 -l:libGL.so.1 -o "$build/ngui_geometry"
MESA_SHADER_CACHE_DISABLE=true EGL_PLATFORM=surfaceless LIBGL_ALWAYS_SOFTWARE=1 "$build/ngui_geometry"
