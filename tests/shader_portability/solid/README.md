# Open solid-color Vita route

The optional untextured/unlit program covers the four solid map crosshair
rectangles and the existing solid warmup. It compiles the pinned vitaGL
`76f43e6` baseline Cg pair using the clean open compiler (pin and host
dependency notes in [the NGUI pair notes](../ngui_tint/PAIR.md)). It reuses
the current projection, modelview and color without changing draw order,
the scissor, blend factors, or texture state. The original fixed-function
quad remains the fallback if the open pair isn't enabled or fails to link.

The program is produced on the PC; no checked-in GXP or Sony compiler
file is needed. The input conversion accepts only the tested exact GXP
pair (hash and length); GXM validation and link/parameter checks still
apply normally. The existing game runtime compiler requirement remains
unchanged for all other draw paths.

```sh
python3 tests/shader_portability/solid/extract.py /path/to/open-shacccg /path/to/vitaGL-76f43e6 /new/solid
openshacccg_compile --stage vertex /new/solid/solid.v.cg /new/solid/solid.v.gxp
openshacccg_compile --stage fragment /new/solid/solid.f.cg /new/solid/solid.f.gxp
cp /path/to/open-shacccg/LICENSE /new/solid/LICENSE.open-shacccg

CC_OPEN_SOLID_TEST=1 bash tests/open_launch_shader/build-vita.sh /path/to/pinned/toolchain /new/solid /new/solid-vita
CC_OPEN_SOLID_TEST=1 bash tests/open_launch_shader/replay-vita3k.sh /path/to/Vita3K-AppDir /new/solid-vita/draw.vpk /new/solid-replay

Vita3K --recompile-shader /new/solid/solid.v.gxp > /new/solid/solid.v.log 2>&1
Vita3K --recompile-shader /new/solid/solid.f.gxp > /new/solid/solid.f.log 2>&1
LIBGL_ALWAYS_SOFTWARE=1 python3 tests/shader_portability/solid/check_draw.py /new/solid/solid.v.log /new/solid/solid.f.log
```

With fixed-function still available, the optional Mono build flag is
`CC_OPEN_SOLID_GXP=/new/solid` and the AOT CMake flag is
`-DCC_OPEN_SOLID_GXP=/new/solid`. For AOT, first stage the matching
`LICENSE.open-shacccg` as `licenses/open-shacccg-LICENSE` in the exact data
stage used by CMake and packaging.

Vita3K initialized the pair, ran the game's `cc_map_marks()` crosshair path
with no markers, then drew a synthetic transformed translucent rectangle.
The fixture checked that blending and scissor remained enabled, GL reported
no errors, and the app exited normally. This is a draw-dispatch test, not
Vita3K framebuffer evidence. As a separate pixel test, Mesa EGL rendered both
offline-translated stages and compared to direct GLSL: 5,532 of 6,144 RGBA
pixels exact; all channels within one 8-bit value, including scissoring,
blending and a perspective transform. Game UI pixels and physical Vita
remain unverified.
