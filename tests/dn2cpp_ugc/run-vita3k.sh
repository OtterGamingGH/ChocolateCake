#!/usr/bin/env bash
# This synthetic app does not load Steam, games, device firmware, or shaders.
set -euo pipefail
emu=$(realpath "${1:?Vita3K Linux AppDir}")
vpk=$(realpath "${2:?fixture VPK}")
udev=$(realpath "${3:?path to headless_devices.c}")
base=$(realpath -m "${4:?new emulator working directory}")
mkdir "$base"
export HOME="$base" XDG_DATA_HOME="$base/data" XDG_CONFIG_HOME="$base/config" XDG_CACHE_HOME="$base/cache" XDG_RUNTIME_DIR="$base/runtime"
root="$XDG_DATA_HOME/Vita3K/Vita3K"
app="$root/ux0/app/CCUGC0001"
mkdir -p "$XDG_RUNTIME_DIR" "$XDG_CONFIG_HOME/Vita3K" "$app" "$root/ux0/user" "$base/stub"
chmod 700 "$XDG_RUNTIME_DIR"
ln -s Vita3K/ux0 "$XDG_DATA_HOME/Vita3K/ux0"
unzip -qo "$vpk" -d "$app"
printf 'initial-setup: true\nshow-welcome: false\nbackend-renderer: OpenGL\npref-path: "%s"\n' "$root" > "$XDG_CONFIG_HOME/Vita3K/config.yml"
cc -shared -fPIC -O2 "$udev" -Wl,-soname,libudev.so.1 -o "$base/stub/libudev.so.1"
export QT_QPA_PLATFORM=offscreen SDL_VIDEO_DRIVER=offscreen SDL_AUDIO_DRIVER=dummy SDL_JOYSTICK_DISABLE_UDEV=1 SDL_HIDAPI_UDEV=0
export LIBGL_DRIVERS_PATH="$emu/lib/dri" EGL_PLATFORM=surfaceless APPDIR="$emu"
export MESA_GL_VERSION_OVERRIDE=4.6 MESA_GLSL_VERSION_OVERRIDE=460
status=0
timeout -k 3 35 "$emu/lib/ld-linux-x86-64.so.2" --library-path "$base/stub:$emu/lib:$emu/lib/pulseaudio:$emu/lib/libproxy:$emu/lib/mbedtls3" "$emu/shared/bin/Vita3K" --frontend sdl -B OpenGL -r CCUGC0001 > "$base/vita3k.log" 2>&1 || status=$?
[[ $status == 0 || $status == 124 ]]
grep -x 'CC_AOT_UGC_PASS' "$root/ux0/data/cc-ugc-fixture/log.txt"
grep -F "The app exited with code 0" "$base/vita3k.log"
if grep -Ei 'Unhandled SIG|Unhandled access' "$base/vita3k.log"; then exit 1; fi
