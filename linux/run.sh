#!/bin/bash
set -eu
root=$(cd "$(dirname "$0")" && pwd)
# AOT is primary when installed; never silently retry a failed AOT session
# with Mono. The explicit switch is also inherited by regression subprobes.
if [[ ${1:-} == --mono ]]; then export CC_BACKEND=mono; shift; fi
if [[ ${1:-} == --aot ]]; then export CC_BACKEND=aot; shift; fi
aot_player=${CC_AOT_PLAYER:-"$root/player-aot"}
backend=${CC_BACKEND:-}
if [[ -z $backend ]]; then
    if [[ -x $aot_player ]]; then backend=aot; else backend=mono; fi
fi
case "$backend" in
    aot) player=$(realpath -m "$aot_player"); profile=chocolatecake-evolved-aot ;;
    mono) player="$root/player"; profile=chocolatecake-evolved ;;
    *) echo "Choose CC_BACKEND=aot or CC_BACKEND=mono" >&2; exit 2 ;;
esac
export CC_BACKEND="$backend"
if [[ ! -x $player ]]; then
    echo "$backend launcher not installed. Use --mono for an installed Mono fallback." >&2
    exit 2
fi
if [[ $backend == aot && ! -f "$root/cc_data_list.h" ]]; then
    echo "The AOT launcher needs the verified external data package." >&2
    exit 2
fi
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
    work="${XDG_DATA_HOME:-$HOME/.local/share}/$profile"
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
    if [[ -f "$root/media/spread-dots.bin" || -f "$root/media/world-portrait.rgba" || -f "$root/frontend/file-rows.bin" || -f "$root/frontend/achievements.bin" || -f "$root/frontend/title-sidebar.bin" || -f "$root/frontend/auto-pause.bin" || -f "$root/frontend/official-scenarios.bin" ]]; then
        if [[ -e app0: && ! -L app0: ]]; then
            echo "Reserved launcher path already exists at $work/app0:. Leaving it unchanged." >&2
            exit 2
        fi
        ln -sfnT "$root" app0:
    fi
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
    exec "$player" "$root/lib" "$root/etc" "ux0:data/Evolved/Runtime/Managed/Player.exe" "$@"
fi
ln -sfn "$root" "app0:"
for f in "$root"/data/*; do ln -sfn "$f" "ux0:data/Evolved/${f##*/}"; done
exec "$player" "$root/lib" "$root/etc" "$root/Managed/Player.exe" "$@"
