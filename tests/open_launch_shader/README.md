# ChocolateCake open screen-texture shader and first-boot cache

This opt-in path covers **unlit, unblended full-screen textures**: the
launch picture, title backdrop, cached menu backdrop, and direct RGBA
background. The separately opt-in NV12 path also tests intro video.
Both preserve the existing 960×544 orthographic
position/UV mapping and reuses one cached matrix/UV and pass-through sampler
pair. NV12 still uses the platform texture format and its BT.601 conversion;
the shader does not decode or convert the video's planes. Blended NGUI widgets,
world rendering, and fixed-function warmup still use the existing paths. This does not replace the game’s required
vitaGL runtime compiler or translate Unity/DXBC shaders.

When enabled, a cache miss runs `vsc_compile_spirv` from open-shacccg
`26da8ebc44717147d002c60d4a80cd6604aace7f`. Each exactly sized GXP must match its
known SHA-256 before vitaGL sees it. Writes use same-directory temporary files
and replacement after close. Hits do not call the compiler; a truncated, stale,
or mismatched file is ignored and rebuilt for that stage only. A failed write
does not prevent using valid, newly compiled shaders in that process. The
separate cache lives in `ux0:data/ChocolateCake/cache-open-launch` (test profile
uses its own directory). It never writes to the assets, saves, or vitaGL's own
fixed-function cache. The build removes open-shacccg's separate compatibility
API object from the linked archive, so this cannot replace the actual SDK
shader compiler for any other path.

## Reproduction

Use the source revision above, the pinned vitaGL 76f43e6 from ChocolateCake's
existing toolchain, VitaSDK, Ninja, GNU C++17, glslang 15.2.0 and SPIRV-Tools
2025.1. Linux tests also need OpenSSL development headers, Mesa EGL 4.3,
`moderngl==5.12.0` and `glcontext==3.0.0`.

```sh
export VITASDK=/path/to/VitaSDK
bash tools/prepare-open-launch.sh /path/to/clean/open-shacccg /new/open-inputs
bash tests/open_launch_shader/cache-linux.sh /new/open-inputs /new/host-cache-test
bash tests/open_launch_shader/replay-linux.sh /path/to/Vita3K-AppDir /new/host-cache-test/cache /new/linux-draw
bash tests/open_launch_shader/build-vita.sh /path/to/pinned/toolchain /new/open-inputs /new/vita-fixture
bash tests/open_launch_shader/replay-vita3k.sh /path/to/Vita3K-AppDir /new/vita-fixture/draw.vpk /new/vita-replay

CC_OPEN_RGBA_TEST=1 bash tests/open_launch_shader/build-vita.sh /path/to/pinned/toolchain /new/open-inputs /new/rgba-fixture
CC_OPEN_RGBA_TEST=1 bash tests/open_launch_shader/replay-vita3k.sh /path/to/Vita3K-AppDir /new/rgba-fixture/draw.vpk /new/rgba-replay

CC_OPEN_NV12_TEST=1 bash tests/open_launch_shader/build-vita.sh /path/to/pinned/toolchain /new/open-inputs /new/nv12-fixture
CC_OPEN_NV12_TEST=1 bash tests/open_launch_shader/replay-vita3k.sh /path/to/Vita3K-AppDir /new/nv12-fixture/draw.vpk /new/nv12-replay
```

The Linux run compares every pixel (960×544 RGBA) of a synthetic four-color
atlas after Vita3K's offline translation. The Vita3K fixture requires two cold
compiles, two warm cache hits, and after truncation, one repair. It checks GXM
program validation, vitaGL link and zero app exit on each run. **This is not a
Vita3K screenshot test.** An optional `CC_LAUNCH_PIXEL_TEST=1` fixture dispatched
the program but the pinned Vita3K OpenGL path faulted during framebuffer
readback. Vita3K pixels, physical Vita, and full-game visual parity remain
unverified.

The RGBA fixture exercises the four real graphics entry points with
synthetic surfaces in a disposable profile. Vita3K completed all four,
with zero GL error and zero app exit on cold, warm, and one-stage repair
runs. It checks draw dispatch, not Vita3K pixel readback or a full-game boot.

The NV12 fixture uploads a synthetic two-plane BT.601 image through the
same vitaGL API as the intro, then calls the real `cc_video_quad()` and
`cc_swap()` entry points. Vita3K initialized the open pair, dispatched the
draw with no GL error and exited normally. This verifies the texture
format/binding and draw path: no pixel readback, cutscene playback, audio,
or physical-Vita test is claimed. Without an available open pair, the
video retains the previous fixed-function fallback.

The real port can be built with `CC_OPEN_LAUNCH_INPUTS=/new/open-inputs` for
private experiments. To also try NV12, add `CC_OPEN_NV12=1` to the Mono build
environment or `-DCC_OPEN_NV12=ON` to the AOT CMake options. The standard
intro path is unchanged unless explicitly enabled. Default builds do not
enable either change. The fallback
still draws via existing fixed function if the optional program won't
initialize. The real port's exact matched data, runtime compiler,
and all other platform prerequisites remain required even with this flag.
