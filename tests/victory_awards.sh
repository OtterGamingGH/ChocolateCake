#!/bin/bash
# STAGE PACKED-LINUX-DIRECTORY [mcs compiler]. Only runs in a temporary profile.
set -eu
source_dir=$(cd "$(dirname "$0")" && pwd)
stage=$(realpath "$1")
name=$(realpath "$2")
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
mkdir "$work/Managed"
ln -s "$stage"/Managed/*.dll "$work/Managed/"
refs=()
for a in UnityEngine.CoreModule netstandard Assembly-CSharp ChocolateCake;do refs+=("-r:$stage/Managed/$a.dll");done
shift 2
if [[ $# == 0 ]];then set -- mcs;fi
"$@" "${refs[@]}" -out:"$work/Managed/Test.exe" "$source_dir/victory_awards.cs"
awk '$2!=65535 {print $2}' "$source_dir"/../trophies/vita{,2}.tsv > "$work/eligible.txt"
cd "$work"

mkdir -p 'ux0:data/Evolved'
ln -s "$name/Evolved"/{Content,Runtime} ux0:data/Evolved/
export LD_LIBRARY_PATH="$name/lib" MONO_PATH="$name/lib/mono/4.5" MONO_CFG_DIR="$name/etc" SDL_VIDEODRIVER=offscreen SDL_AUDIODRIVER=dummy LIBGL_ALWAYS_SOFTWARE=1 CC_TRACE_AWARDS=1
timeout 60 "$name/player" "$name/lib" "$name/etc" "$work/Managed/Test.exe" --skip-intro
