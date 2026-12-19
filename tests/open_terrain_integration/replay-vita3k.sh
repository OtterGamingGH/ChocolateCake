#!/usr/bin/env bash
# Real production opt-in terrain API fixture, not the game. No module is injected.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
emu=$(realpath "${1:?Vita3K Linux AppDir}")
vpk=$(realpath "${2:?fixture VPK}")
base=$(realpath -m "${3:?fresh output directory}")
mkdir "$base"
export HOME="$base" XDG_DATA_HOME="$base/data" XDG_CONFIG_HOME="$base/config" XDG_CACHE_HOME="$base/cache" XDG_RUNTIME_DIR="$base/runtime"
root="$XDG_DATA_HOME/Vita3K/Vita3K"
app="$root/ux0/app/CCAO00006"
mkdir -p "$XDG_RUNTIME_DIR" "$XDG_CONFIG_HOME/Vita3K" "$app" "$root/ux0/user" "$base/stub"
chmod 700 "$XDG_RUNTIME_DIR"
ln -s Vita3K/ux0 "$XDG_DATA_HOME/Vita3K/ux0"
unzip -qo "$vpk" -d "$app"
printf 'initial-setup: true\nshow-welcome: false\nbackend-renderer: OpenGL\npref-path: "%s"\n' "$root" > "$XDG_CONFIG_HOME/Vita3K/config.yml"
cc -shared -fPIC -O2 "$here/../headless_devices.c" -Wl,-soname,libudev.so.1 -o "$base/stub/libudev.so.1"
export QT_QPA_PLATFORM=offscreen SDL_VIDEO_DRIVER=offscreen SDL_AUDIO_DRIVER=dummy SDL_JOYSTICK_DISABLE_UDEV=1 SDL_HIDAPI_UDEV=0
export LIBGL_DRIVERS_PATH="$emu/lib/dri" EGL_PLATFORM=surfaceless APPDIR="$emu"
export MESA_GL_VERSION_OVERRIDE=4.6 MESA_GLSL_VERSION_OVERRIDE=460
extra=()
[[ ${CC_VITA3K_COLOR_SURFACE:-0} != 1 ]] || extra+=(--color-surface-debug)
status=0
timeout -k 2 "${SMOKE_SECONDS:-15}" "$emu/lib/ld-linux-x86-64.so.2" --library-path "$base/stub:$emu/lib:$emu/lib/pulseaudio:$emu/lib/libproxy:$emu/lib/mbedtls3" \
    "$emu/shared/bin/Vita3K" "${extra[@]}" --frontend sdl -B OpenGL -r CCAO00006 > "$base/emulator.log" 2>&1 || status=$?
[[ $status == 0 || $status == 124 ]]
cp "$root/ux0/data/cc-open-terrain-integration/run.log" "$base/run.log"
cat "$base/run.log"
grep -xq 'CC_OPEN_TERRAIN_INTEGRATION_PASS' "$base/run.log"
grep -Fq 'The app exited with code 0' "$base/emulator.log"
if grep -Ei 'Unhandled SIG|Unhandled access' "$base/emulator.log"; then exit 1;fi
