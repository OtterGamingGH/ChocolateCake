#!/usr/bin/env bash
# Prepare an opt-in experimental AOT reference stage. Do not package it with Mono.
set -euo pipefail
stage=$(realpath "${1:?original stage containing Managed/}")
dest=$(realpath -m "${2:?fresh AOT stage output}")
if [[ -e "$dest" || "$dest/" == "$stage/"* ]]; then
    echo "Choose a fresh output directory outside the original stage" >&2
    exit 1
fi
here=$(cd "$(dirname "$0")" && pwd)
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
bash "$here/stage-dn2cpp-platform.sh" "$stage" "$scratch/platform"
bash "$here/dn2cpp-zip-reference.sh" "$scratch/platform/Managed" "$scratch/Managed"
mkdir -- "$dest"
mv -- "$scratch/Managed" "$dest/"
