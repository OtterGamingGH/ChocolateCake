#!/bin/bash
set -eu
root=$(cd "$(dirname "$0")" && pwd)
if [[ -f "$root/cc_data_list.h" && ! -f "$root/Evolved/Content/pack.id" ]]; then
    echo "Extract the matching Vita data ZIP into $root so Evolved is next to run.sh." >&2
    exit 11
fi
if [[ ${1:-} == --probe-music ]]; then exec python3 "$root/music_probe.py"; fi
if [[ ${1:-} == --probe-menus ]]; then exec python3 "$root/menu_probe.py"; fi
if [[ ${1:-} == --probe-setup ]]; then exec python3 "$root/setup_probe.py"; fi
export LD_LIBRARY_PATH="$root/lib${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
export MONO_PATH="$root/lib/mono/4.5"
export MONO_CFG_DIR="$root/etc"
if [[ ${1:-} == --probe-intro || ${1:-} == --probe-skip || ${1:-} == --probe || ${1:-} == --probe-xenolith || ${1:-} == --trace ]]; then
    work=$(mktemp -d "$PWD/evolved-check.XXXXXXXX")
    export SDL_VIDEODRIVER=offscreen SDL_AUDIODRIVER=dummy LIBGL_ALWAYS_SOFTWARE=1
    echo "Probe output in $work"
else
    work="${XDG_DATA_HOME:-$HOME/.local/share}/chocolatecake-evolved"
fi
mkdir -p "$work/ux0:data/Evolved"
# Seed only a new temporary trace profile, never a player's directory.
if [[ ${1:-} == --trace && -n ${CC_TRACE_WINS:-} ]]; then
    for kind in BACTERIA VIRUS FUNGUS NEURAX PARASITE PRION NECROA NANO_VIRUS BIO_WEAPON SIMIAN_FLU VAMPIRE; do
        echo 2 > "$work/ux0:data/Evolved/completion-Classic-$kind-.txt"
        if [[ $kind == VIRUS && $CC_TRACE_WINS == two ]]; then break; fi
    done
fi
if [[ ${1:-} == --trace && ${CC_TRACE_GENES:-} == bonus_dna ]]; then
    echo bonus_dna > "$work/ux0:data/Evolved/genes.cfg"
fi
cd "$work"
if [[ -f "$root/cc_data_list.h" ]]; then
    # Keep profiles and local scenarios outside the shipped payload.
    # An old profile may contain links to 01.17 files. Leave them alone.
    for name in Content Runtime; do
        dest="ux0:data/Evolved/$name"
        if [[ -e "$dest" && ! -L "$dest" ]]; then
            echo "Reserved data path already exists at $work/$dest. Leaving it unchanged." >&2
            exit 2
        fi
        ln -sfnT "$root/Evolved/$name" "$dest"
    done
    exec "$root/player" "$root/lib" "$root/etc" "ux0:data/Evolved/Runtime/Managed/Player.exe" "$@"
fi
ln -sfn "$root" "app0:"
for f in "$root"/data/*; do ln -sfn "$f" "ux0:data/Evolved/${f##*/}"; done
exec "$root/player" "$root/lib" "$root/etc" "$root/Managed/Player.exe" "$@"
