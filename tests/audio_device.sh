#!/bin/bash
# Host check for the Vita-only kernel I/O, priority, retry and pump paths.
set -eu
here=$(cd "$(dirname "$0")/.." && pwd)
media=$(realpath "$1")
w=$(mktemp -d)
trap 'rm -rf "$w"' EXIT
cd "$w"
mkdir -p ux0:data/Evolved/Content psp2/kernel psp2/io
ln -s "$media" ux0:data/Evolved/Content/media
touch psp2/kernel/{cpu,processmgr,threadmgr}.h psp2/io/fcntl.h
cc -std=c11 -O2 -Wall -Werror -I. -I"$here/tests/audio" -I"$here/vita" -pthread "$here/tests/audio/device.c" -o simulate
timeout 18 ./simulate
