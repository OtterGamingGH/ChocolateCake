# Open shader portability fixture

This test uses no game assets or proprietary runtime. It compiles an original
matrix/UV vertex fixture and a sampler fragment through
[open-shacccg](https://github.com/frangarcj/open-shacccg) revision
`26da8ebc44717147d002c60d4a80cd6604aace7f`, validates the SPIR-V, and inspects
the resulting GXPs. It then uses [Vita3K 4696](https://github.com/Vita3K/Vita3K-builds/releases/tag/4696)
to translate those GXPs offline. A Mesa EGL draw verifies all 64 RGBA pixels
of an 8×8 four-color atlas exercise, including alpha.

On Linux, use a pristine checkout of the pinned open-shacccg version, GNU
C++17 and binutils, Python, SPIRV-Tools 2025.1 and glslang 15.2. Run:

```bash
bash tests/shader_portability/run.sh /path/to/open-shacccg /path/to/new-output
bash tests/shader_portability/check_vita3k.sh /path/to/Vita3K-AppDir /path/to/new-output
```

The second command additionally needs a 4.3 EGL/OpenGL desktop driver and Python
`moderngl==5.12.0` and `glcontext==3.0.0`. Use the x86-64 AppImage's
`--appimage-extract` to obtain the AppDir. The verified official AppImage
SHA-256 was `d01e9f61c8e18f40888de835662f80a3385ea3ed54ca69577b521c0358f1f638`.
Optional environment overrides: `GLSLANG`, `SPIRV_AS`, `SPIRV_VAL`, `CXX`,
`AR`, and `JOBS`.

Verified locally:

- The open-shacccg host regression executable passed. GNU C++ compilation of
  this pinned source needs an explicit `<array>` include; the runner supplies it.
- GXP 1.5: 344-byte vertex
  `54b088dc5590d962158c00406eebfefab011d479a21ce384f7505074aa3db320`;
  260-byte fragment
  `33b8f21cce319fb9178d08360a6c5f8d09cbfddf8f8a5bdf13cff880bfd7d2c4`.
  Re-running the fixture reproduced the GXP bytes.
- Vita3K's offline translation emitted GLSL 430 for both stages. Mesa llvmpipe
  rendered the translated pair and matched all 64 expected pixels.

A generic glslang vertex output with Position inside the GLSL per-vertex
block was rejected by the pinned narrow backend. A direct HLSL position
passthrough was also rejected. This fixture uses the supported standalone
Position, matrix, and UV profile instead of concealing either limitation.
This is not a full DXBC pipeline, not a game boot or hardware test, and not a
runtime drop-in for Sony's `libshacccg.suprx`.
