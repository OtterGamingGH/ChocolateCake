#!/bin/sh
# Host smoke test for the native adapter. The SDK and hardware are not used.
set -eu
cd "$(dirname "$0")"
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
mkdir -p "$tmp/psp2" "$tmp/mono/metadata"
touch "$tmp/psp2/ime_dialog.h" "$tmp/mono/metadata/object.h"
"${CC:-cc}" -std=c11 -Wall -Wextra -Werror -I"$tmp" ime.c -o "$tmp/ime"
"$tmp/ime"
