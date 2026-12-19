#!/usr/bin/env bash
# Short x86_64 AppDir smoke test. Use your own Vita3K and runtime module.
set -eu
expect=${SMOKE_EXPECT:-managed}
case "$expect" in
    managed) want_args=4 ;;
    missing-compiler) want_args=3 ;;
    *) echo "Invalid SMOKE_EXPECT: $expect" >&2; exit 2 ;;
esac
if (( $# != want_args )); then
    echo "Usage: $0 AppDir release.vpk Evolved libshacccg.suprx" >&2
    echo "An existing runtime-modules.zip is also supported." >&2
    echo "For the prerequisite regression: SMOKE_EXPECT=missing-compiler $0 AppDir release.vpk Evolved" >&2
    exit 2
fi
emu=$(realpath "$1")
data=$(realpath "$3")
test -x "$emu/shared/bin/Vita3K"
test -f "$data/Content/pack.id"
test -d "$data/Runtime"
base=$(mktemp -d)
trap 'rm -rf -- "$base"' EXIT
base=$(realpath "$base")
out=$(mktemp -d "$PWD/vita-smoke.XXXXXXXX")
echo "Smoke logs in $out"
export HOME=$base XDG_DATA_HOME=$base/data XDG_CONFIG_HOME=$base/config XDG_CACHE_HOME=$base/cache XDG_RUNTIME_DIR=$base/runtime
root="$XDG_DATA_HOME/Vita3K/Vita3K"
app="$root/ux0/app/CHOC00001"
mkdir -p "$XDG_RUNTIME_DIR" "$XDG_CONFIG_HOME/Vita3K" "$app" "$root/ux0/data/ChocolateCake" "$base/empty"
chmod 700 "$XDG_RUNTIME_DIR"
# Some SDL frontends look for the title under a second, legacy directory.
ln -s Vita3K/ux0 "$XDG_DATA_HOME/Vita3K/ux0"
cp -a --reflink=auto "$data" "$root/ux0/data/Evolved"
unzip -qo "$2" -d "$app"
if [[ $expect == managed ]]; then
    module=$(realpath "$4")
    case "$module" in
      *.suprx)
        test -s "$module"
        install -D -m 0644 "$module" "$root/ur0/data/libshacccg.suprx" ;;
      *.zip)
        # Import only the compiler module from an existing, authorized pack.
        # Vita3K 4696 provides kubridge HLE; a kernel plugin is not needed here.
        unzip -qo "$module" ur0/data/libshacccg.suprx -d "$root"
        test -s "$root/ur0/data/libshacccg.suprx" ;;
      *) echo "Use your own libshacccg.suprx or existing runtime-modules.zip" >&2; exit 2 ;;
    esac
fi
if [[ -n ${VITA_VS0:-} ]]; then cp -a --reflink=auto "$(realpath "$VITA_VS0")" "$root/vs0"; fi
printf 'initial-setup: true\nshow-welcome: false\nbackend-renderer: OpenGL\npref-path: "%s"\n' "$root" >"$XDG_CONFIG_HOME/Vita3K/config.yml"
cc -shared -fPIC -O2 "$(dirname "$0")/headless_devices.c" -Wl,-soname,libudev.so.1 -o "$base/empty/libudev.so.1"
export QT_QPA_PLATFORM=offscreen SDL_VIDEO_DRIVER=offscreen SDL_AUDIO_DRIVER=dummy SDL_JOYSTICK_DISABLE_UDEV=1 SDL_HIDAPI_UDEV=0
export LIBGL_DRIVERS_PATH="$emu/lib/dri" EGL_PLATFORM=surfaceless APPDIR="$emu"
export MESA_GL_VERSION_OVERRIDE=4.6 MESA_GLSL_VERSION_OVERRIDE=460
status=0
timeout -k 3 "${SMOKE_SECONDS:-15}" "$emu/lib/ld-linux-x86-64.so.2" \
    --library-path "$base/empty:$emu/lib:$emu/lib/pulseaudio:$emu/lib/libproxy:$emu/lib/mbedtls3" \
    "$emu/shared/bin/Vita3K" --frontend sdl -B OpenGL -r CHOC00001 >"$out/vita3k.log" 2>&1 || status=$?
log="$root/ux0/data/ChocolateCake/runtime.log"
if [[ -f $log ]]; then cp "$log" "$out/runtime.log"; tail -5 "$log"; fi
if [[ $expect == missing-compiler ]]; then
    # The app can exit itself after its message or be stopped by the bounded
    # test window while that message is visible. Neither case is a boot pass.
    case "$status" in
        0|1|124) ;;
        *) echo "Unexpected emulator exit $status" >&2; exit 1 ;;
    esac
    grep -q 'Shader compiler module missing' "$log"
    if grep -Ei 'begin vitaGL|Managed startup|fatal|unhandled exception' "$log"; then exit 1; fi
    if grep -Ei 'Unhandled SIG|Unhandled access' "$out/vita3k.log"; then exit 1; fi
    echo "Missing compiler detected before graphics initialization (emulator exit $status)."
    exit 0
fi
[[ $status == 124 ]] || { echo "Unexpected emulator exit $status" >&2; exit 1; }
grep -q 'Headless test monitor ready' "$out/vita3k.log"
grep -q 'Managed startup scene=level0.bin' "$log"
if grep -Ei 'fatal|unhandled exception' "$log"; then exit 1; fi
echo 'Managed startup reached within the smoke window.'
if grep -i 'Intro: .*failed' "$log"; then
    echo 'Movie playback unavailable in this test profile.' >&2
fi
if grep -q 'Title presented. Waiting for input.' "$log"; then
    echo 'Title presented and waiting for input.'
elif [[ ${SMOKE_TITLE:-0} == 1 ]]; then
    echo 'Title was not observed within the smoke window.' >&2
    exit 1
fi
