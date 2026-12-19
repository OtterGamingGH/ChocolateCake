#!/usr/bin/env bash
# Launch only isolated shader fixtures, not the game.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
emu=$(realpath "${1:?Vita3K Linux AppDir}")
vpk=$(realpath "${2:?fixture VPK}")
base=$(realpath -m "${3:?fresh output directory}")
mkdir "$base"
export HOME="$base" XDG_DATA_HOME="$base/data" XDG_CONFIG_HOME="$base/config" XDG_CACHE_HOME="$base/cache" XDG_RUNTIME_DIR="$base/runtime"
root="$XDG_DATA_HOME/Vita3K/Vita3K"
id=CCOPN0001
expected=${CC_LAUNCH_TEST_EXPECT:-CC_OPEN_LAUNCH_CACHE_PASS}
if [[ ${CC_OPEN_NGUI_TEST:-0} == 1 ]]; then
    id=CCOPN0003
    expected=CC_OPEN_NGUI_RUNTIME_PASS
elif [[ ${CC_OPEN_NV12_TEST:-0} == 1 ]]; then
    id=CCOPN0004
    expected=CC_OPEN_NV12_RUNTIME_PASS
elif [[ ${CC_OPEN_SOLID_TEST:-0} == 1 ]]; then
    id=CCOPN0005
    expected=CC_OPEN_SOLID_RUNTIME_PASS
elif [[ ${CC_OPEN_RGBA_TEST:-0} == 1 ]]; then
    id=CCOPN0002
    expected=CC_OPEN_RGBA_ROUTES_PASS
fi
app="$root/ux0/app/$id"
mkdir -p "$XDG_RUNTIME_DIR" "$XDG_CONFIG_HOME/Vita3K" "$app" "$root/ux0/user" "$base/stub"
chmod 700 "$XDG_RUNTIME_DIR"
ln -s Vita3K/ux0 "$XDG_DATA_HOME/Vita3K/ux0"
unzip -qo "$vpk" -d "$app"
printf 'initial-setup: true\nshow-welcome: false\nbackend-renderer: OpenGL\npref-path: "%s"\n' "$root" > "$XDG_CONFIG_HOME/Vita3K/config.yml"
cc -shared -fPIC -O2 "$here/../headless_devices.c" -Wl,-soname,libudev.so.1 -o "$base/stub/libudev.so.1"
export QT_QPA_PLATFORM=offscreen SDL_VIDEO_DRIVER=offscreen SDL_AUDIO_DRIVER=dummy SDL_JOYSTICK_DISABLE_UDEV=1 SDL_HIDAPI_UDEV=0
export LIBGL_DRIVERS_PATH="$emu/lib/dri" EGL_PLATFORM=surfaceless APPDIR="$emu"
export MESA_GL_VERSION_OVERRIDE=4.6 MESA_GLSL_VERSION_OVERRIDE=460
invoke(){
    local label=$1 status=0
    timeout -k 2 "${SMOKE_SECONDS:-12}" "$emu/lib/ld-linux-x86-64.so.2" --library-path "$base/stub:$emu/lib:$emu/lib/pulseaudio:$emu/lib/libproxy:$emu/lib/mbedtls3" "$emu/shared/bin/Vita3K" --frontend sdl -B OpenGL -r "$id" > "$base/$label-emulator.log" 2>&1 || status=$?
    local dir="$root/ux0/data/cc-open-launch-fixture"
    [[ $status == 0 || $status == 124 ]]
    cp "$dir/run.log" "$base/$label.log"
    cat "$base/$label.log"
    grep -xq "$expected" "$base/$label.log"
    if [[ $id == CCOPN0002 || $id == CCOPN0004 ]]; then
        grep -xq 'Open launch shader: GXM program ready' "$base/$label.log"
    fi
    if [[ $id == CCOPN0005 ]]; then
        grep -xq 'Open solid shader: GXM program ready' "$base/$label.log"
    fi
    grep -Fq 'The app exited with code 0' "$base/$label-emulator.log"
    if grep -Ei 'Unhandled SIG|Unhandled access' "$base/$label-emulator.log"; then return 1;fi
}
if [[ $id == CCOPN0003 ]]; then
    invoke tint
    exit 0
elif [[ $id == CCOPN0004 ]]; then
    invoke nv12
elif [[ $id == CCOPN0005 ]]; then
    invoke solid
    exit 0
fi
invoke cold
[[ $(grep -c 'compiled and cached' "$base/cold.log") == 2 ]]
invoke warm
[[ $(grep -c 'cache hit' "$base/warm.log") == 2 ]]
cache="$root/ux0/data/cc-open-launch-fixture/cache"
files=("$cache"/*.gxp)
[[ ${#files[@]} == 2 ]]
printf 'deliberately truncated cache entry\n' > "${files[0]}"
invoke repair
grep -q 'invalid cache ignored' "$base/repair.log"
[[ $(grep -c 'compiled and cached' "$base/repair.log") == 1 ]]
