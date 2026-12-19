# Clean compiler: single-texture modulate with interpolated vertex tint

For the full unmodified vertex/fragment pair, see [PAIR.md](PAIR.md).

Backend patch base: open compiler `26da8ebc44717147d002c60d4a80cd6604aace7f`.
Apply `compiler-ngui-tint.patch` to that compiler checkout and build its
Linux CLI with glslang, SPIRV-Tools and SPIRV-Cross. The dependency
compatibility patch for older SPIRV-Cross is separate. This patch changes no
Vita runtime/cache behavior, uses no proprietary compiler files, and does
not add support for arbitrary textured shaders.

Starting from pinned vitaGL `76f43e6`, construct the NGUI single-texture
MODULATE variant (`num_textures=1`, `has_colors=1`, no alpha test/fog/lights/
sRGB conversion/sprite coordinates). The exact shape is `tex2D(tex, uv) * tint`
on TEXCOORD0 and COLOR0, with a singleton sampler rather than the one-element
sampler array. The existing typed frontend cannot consume Glslang's legacy
sampler array SPIR-V for the unmodified Cg. The self-contained
`modulate.cg` fixture expresses just the supported operations. Its source
size/contents are not asserted to match the pinned shader file.

```sh
openshacccg_compile --stage fragment modulate.cg ngui.f.gxp
python3 path/to/open/compiler/tools/gxp_info.py ngui.f.gxp
# Vita3K's existing offline translator; redirect log stdout and stderr together.
Vita3K --recompile-shader ngui.f.gxp > ngui.f.gxp.log 2>&1
LIBGL_ALWAYS_SOFTWARE=1 python3 check_ngui_tint.py ngui.f.gxp.log
```

The fragment declares one sampler at unit 0, no uniforms or literals, two
interpolators, and four primary instructions. Vita3K produced a texture
query on TEXCOORD0 (location 4) and COLOR0 (location 1), a component-wise
multiplication, and an F16 output pack. On Mesa llvmpipe this matched direct
GLSL within 1/255 on each RGBA channel across 1,024 pixels: constant vertex tint,
interpolated tint, and interpolation alpha-blended over dark and light
backgrounds. Tests use an independently implemented vertex shader to isolate
the fragment. The full pinned Cg stage pair is **not** validated: with vertex
colors enabled the pre-existing open vertex profile emits UV padding writes
that Vita3K translates as self-moves, and Mesa eliminates the UV input.
No game UI pixels or Vita hardware behavior were verified.
