# ChocolateCake terrain shader feasibility

This harness uses the public pinned vitaGL `76f43e6` Cg templates with
synthetic triangle geometry and a synthetic texture. It does not read a game
file, use a proprietary shader compiler, install a shader module, or edit the
runtime. Screenshots are from Mesa running Vita3K's offline translation and
are **fixtures, not gameplay footage or a Vita3K game boot**.

Use the host open compiler from the [paired NGUI fixture](../), with typed
glslang/SPIRV-Tools/SPIRV-Cross support and both exact-pair changes. Use Vita3K
4696 AppDir and Mesa EGL, Python ModernGL 5.12.0, glcontext 3.0.0, and Pillow.

```sh
bash tests/shader_portability/terrain/run.sh   /path/to/clean/open-shacccg /path/to/paired/openshacccg_compile   /path/to/vitaGL-76f43e6 /path/to/Vita3K-AppDir /path/to/new-output
```

## Actual fixed-function shader states

The stock toolchain builds without `HAVE_WVP_ON_GPU`. The draw uses one
texture, default modulate, no color array, float vertex attributes, no fog,
no alpha test, no sRGB toggle, no clip planes, and no point sprites:

- **Land:** one enabled light and normal array, smooth shading, no
  `GL_NORMALIZE`. The draw calls for a directional light with W=0, but that
  W is a runtime uniform; the unmodified vertex template therefore contains
  both positional and directional lighting. Land borders and the
  Classic/Cure/Xenolith tint choices change uniform/material values and
  blending, not these shader states.
- **Sea, flow, clouds:** lighting off. Flow may use two successive draws
  with different UV coordinates and opacity; clouds alter the texture matrix.
  Both remain single-texture draws. The exact sea pair produced the same
  bytes as the separately pixel-validated startup texture pair.

The stock land vertex emits 2,628 bytes and the fragment emits 296 bytes
(the same fragment as the exact NGUI pair). Emission is not correctness:
the land vertex's translated control flow operates on incorrect components
for the W-dependent light type and loop. On our 128×96 synthetic probe, stock
land vertex output differed by up to 100/255 per channel from the GLSL
reference (39/255 with exact opaque land material defaults). Removing only
its positional branch did not make it correct:
generic vector construction also misplaced lanes. These land GXPs are **not**
suitable for integration.

## Verified alternative and its limits

For the port's exact opaque land material, specular/emission RGB defaults to
zero, color material tracks ambient and diffuse, the only light is directional,
and the modelview/normal matrices are identity. Precompute
`max(dot(normalize(sun),normal),0)` against the authored normals (leave the
normals' lengths unchanged), and form clamped RGB per vertex from ambient,
diffuse, and the batch's current tint before using the validated open
texture×vertex-tint pair. Do not precompute the final tint permanently;
infections, selections, and Xenolith change it at runtime.

Four renders at 128×96 matched independent directional-light GLSL to at most
1/255 per channel, 46,977 of 49,152 RGBA pixels exact. The CPU-prelighting
alternative is a numerical feasibility proof, not integrated in the game.
A runtime decision would need buffer ownership, measured update cost,
blending/depth and fog state tests, a Vita3K gameplay run, and hardware checks.
It is not a blanket replacement for other lighting/material states.
