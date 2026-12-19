#!/usr/bin/env bash
# Compare game records and scalar results across Windows x64, host C and Vita ARM.
set -euo pipefail
here=$(cd "$(dirname "$0")/.." && pwd)
dll=$(realpath "$1")
stage=$(realpath "$2")
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
flags=(-O1 -w -ffp-contract=off -I"$here/plugin")
cc "${flags[@]}" -fPIC -shared "$stage/plugin/translated.c" -lm -o "$tmp/plugin.so"
: "${VITASDK:?Set VITASDK to the VitaSDK prefix}"
armcc="$VITASDK/bin/arm-vita-eabi-gcc"
"$armcc" "${flags[@]}" -fno-short-enums -c "$stage/plugin/translated.c" -o "$tmp/plugin.o"
# The test supplies OS memory services and the debug formatter in Unicorn.
"$armcc" -nostartfiles -Wl,-Ttext=0x81000000,-e,cc_SetTurn,--unresolved-symbols=ignore-all \
    "$tmp/plugin.o" -lm -lc -lgcc -o "$tmp/plugin.elf"
CC_NATIVE_IMPORTS="$stage/plugin/native-imports.tsv" python3 "$here/tests/plugin_reference.py" "$dll" "$tmp/plugin.so" "$tmp/plugin.elf"
