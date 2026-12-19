# Open compiler test for the pinned vitaGL fixed-function pipeline

This fixture uses no game assets or proprietary compiler. It runs the typed
Cg compiler against 24 production-shaped shader states from LGPL vitaGL
`76f43e6`, the source snapshot accompanying the port's Stardew toolchain
`libvitaGL.a`. It adds a 25th NGUI-like texture/vertex-color state. These
are sampled states, not a trace of every in-game draw. Upstream's reported
24/24 sample uses a different vitaGL revision, `97c50875`.

Use an independently built open-shacccg CLI at
`26da8ebc44717147d002c60d4a80cd6604aace7f`, configured with:

```sh
cmake -S /path/to/open-shacccg -B /path/to/typed-build \
  -DOPENSHACCG_ENABLE_GLSLANG=ON \
  -DOPENSHACCG_ENABLE_SPIRV_TOOLS=ON \
  -DOPENSHACCG_ENABLE_SPIRV_CROSS=ON \
  -DOPENSHACCG_BUILD_TESTS=OFF -DCMAKE_CXX_FLAGS='-include array'
cmake --build /path/to/typed-build --target openshacccg_compile --parallel 2
```

The measured Linux toolchain used Debian 13 packages: glslang 15.1.0,
SPIRV-Tools 2025.1, SPIRV-Headers 1.6.1+1.4.309.0, and SPIRV-Cross
1.4.304.1. The accompanying read-only API shim is for SPIRV-Cross versions
without `Compiler::get_ir()`: apply it to a disposable compiler source copy,
not to this repo. It exposes the existing IR to the existing adapter without
changing generated shader logic. For private distro package extraction set
`CMAKE_PREFIX_PATH` to the extracted `usr`,
`OPENSHACCG_SPIRV_CROSS_INCLUDE_DIR` to its `include`,
`OPENSHACCG_SPIRV_CROSS_CORE_LIBRARY` to the full `libspirv-cross-core.a`
path, and `LIBRARY_PATH` to its multiarch lib folder when linking.
Use only the normal compiler CLI; no proprietary module or oracle is needed.

Then run with Vita3K 4696 AppDir, Python `moderngl==5.12.0` and
`glcontext==3.0.0`, and Mesa EGL:

```sh
bash tests/shader_portability/vitagl_typed/run.sh \
  /path/to/open-shacccg /path/to/typed-build/openshacccg_compile \
  /path/to/vitaGL-76f43e6 /path/to/Vita3K-AppDir /path/to/new-output
```

The untouched pinned matrix emitted 13/25; either exact one-texture startup
stage failed. Treating its one-element matrix and sampler arrays as singleton
uniforms preserved the matrix and sampler names and computations, then emitted
both stages (448-byte vertex and 324-byte fragment). The two GXP files passed
explicit ABI reflection checks. Vita3K translated them offline; Mesa
then matched 64/64 pixels for identity and neutral tint and 64/64
for a half-width transform, reversed-U texture transform, and half RGBA tint.

The NGUI-like fragment still fails after singleton specialization:
`typed generic arithmetic path does not support samplers`. Other branch
failures are in the output TSV. This fixture leaves the Vita app, its
graphics initialization gate, and the shader caches unchanged. It does not
establish a Vita3K game boot or hardware correctness.
