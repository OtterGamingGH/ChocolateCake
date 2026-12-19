# Exact vitaGL single-texture vertex-tint shader pair

First apply `compiler-ngui-tint.patch` to clean open compiler
`26da8ebc44717147d002c60d4a80cd6604aace7f`, then apply
`compiler-ngui-pair-followup.patch`. On SPIRV-Cross 1.4.304 use the
separate compatibility patch (the tested build used it). Build with the
glslang, SPIRV-Tools and SPIRV-Cross paths enabled.

The follow-up handles singleton sampler2D and mat4 arrays loaded by the
legacy Cg front end and extracted at constant index zero, preserving the
original raw shader source. The vertex path recognizes only direct COLOR0,
one position matrix, a TEXCOORD0 transform of `(u,v,0,1)`, and direct point
size. It reuses the supported dedicated UV×matrix instructions instead of
the generic float4 constructor's upper-lane moves. It does not change the
general constructor, differently indexed arrays, or other unsupported
shader shapes.

```sh
python3 extract_ngui_pair.py path/to/open/compiler path/to/vitaGL-76f43e6 exact
openshacccg_compile --stage vertex exact/ngui.v.cg exact/ngui.v.gxp
openshacccg_compile --stage fragment exact/ngui.f.cg exact/ngui.f.gxp
Vita3K --recompile-shader exact/ngui.v.gxp > exact/ngui.v.log 2>&1
Vita3K --recompile-shader exact/ngui.f.gxp > exact/ngui.f.log 2>&1
LIBGL_ALWAYS_SOFTWARE=1 python3 check_ngui_tint_pair.py exact/ngui.v.log exact/ngui.f.log
```

The two exact pinned templates compile to a 452-byte vertex stage (inputs
Nposition/Otexcoord0/Pcolor; uniforms Jwvp/Ktexmat/Mpoint_size) and a 296-byte
fragment stage (sampler tex at unit zero; no uniforms). Vita3K's offline
translator links COLOR0 at location 1 and TEXCOORD0 at location 4. In Mesa
llvmpipe the complete pair matches independent GLSL to at most 1/255 per
channel over 1,024 RGBA pixels (882 exact), including interpolated color,
nontrivial position/UV transforms, and alpha blending over dark and light
backgrounds. The exact original templates and singleton scalarized versions
produce byte-identical GXP. Only triangle draws are tested here.

Of 25 previously prepared pinned vitaGL configurations, 22 now emit GXP
versus 13 with the unchanged compatibility compiler, and all 13 previous
outputs remain byte-identical. Compilation alone does not establish parity
for other variants. The three remaining compile failures are the extended
three-texture and two-texture-color vertices and the precompiled blit vertex.
No Vita3K runtime integration, game UI parity, or physical hardware claim.
