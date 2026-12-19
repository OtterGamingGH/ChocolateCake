# ChocolateCake launch-picture shader and first-boot cache

This experiment covers only the **unlit, unblended launch-picture quad** in
`cc_launch_draw`: the existing 960×544 orthographic position/UV mapping and a
single RGBA texture. The two open compiler profiles are the same matrix/UV and
pass-through sampler from the earlier fixture. The new milestone runs their
compiler and persistent cache on Vita and checks the port's actual coordinate
mapping on Linux. It is not a new game shader translation, not a Unity/DXBC
pipeline, and does not cover NGUI, gameplay, preview lighting or fixed-function
warmup.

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
```

The Linux run compares every pixel (960×544 RGBA) of a synthetic four-color
atlas after Vita3K's offline translation. The Vita3K fixture requires two cold
compiles, two warm cache hits, and after truncation, one repair. It checks GXM
program validation, vitaGL link and zero app exit on each run. **This is not a
Vita3K screenshot test.** An optional `CC_LAUNCH_PIXEL_TEST=1` fixture dispatched
the program but the pinned Vita3K OpenGL path faulted during framebuffer
readback. Vita3K pixels, physical Vita, and full-game visual parity remain
unverified.

The real port can be built with `CC_OPEN_LAUNCH_INPUTS=/new/open-inputs` for
private experiments. Default builds do not enable the change. The fallback
still draws the same asset via existing fixed function if the optional program
won't initialize. The real port's exact matched data, legit runtime compiler,
and all other platform prerequisites remain required even with this flag.
