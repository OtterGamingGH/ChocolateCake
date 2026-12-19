# CakeDX: offline Direct3D shader inventory and intermediate translation

The offline tool reads a matching, locally owned game data folder. It
recognizes bounded DXBC containers by their actual chunk tables and shader
program tokens, not just by counting byte signatures. It deduplicates
byte-identical inputs, runs vkd3d and validates each intermediate with
SPIRV-Tools. Output is private working data, not included in this repository.

```sh
python3 tools/cakedx_spirv.py /path/to/PlagueIncEvolved_Data /new/private/output
# For a first targeted run: --shader '^Custom/(Colored Masked|Graph Line)$'
```

The Python environment needs UnityPy and LZ4. Install `vkd3d-compiler`
and `spirv-val` separately. The tool returns 3 for any rejected translation
and leaves details in `report.json`. Unvalidated binaries have the
`.rejected.spv` suffix and must not go into a graphics pipeline.

## Measured coverage

With vkd3d 1.2 and SPIRV-Tools 2025.1, the audited four original serialized
asset files contained 4,858 DXBC occurrences and 2,540 unique containers.
Of those, 2,538 validated as Vulkan 1.0 SPIR-V: 2,248 fragment and 290 vertex
programs. Two vertex programs failed validation because they used the
Layer builtin without a corresponding capability. This is coverage for the
audited DXBC inputs, not a Unity material, blending or visual-parity test.

The pinned open Vita compiler rejected all 2,538 validated game programs.
The largest groups were fragment uniforms that were not float4 and vertex
programs using multiple uniforms. Consequently this is **not** a
DXBC-to-GXP game pipeline and does not change shipped game shaders.

The separately tested [launch-picture path](tests/open_launch_shader/README.md)
uses original, narrow SPIR-V written for the port's existing quad. Vita3K
verified cold compilation, persistent warm reuse, and recovery from a
truncated cache file. The matched package remains guarded by its regular
fixed-function shader runtime prerequisite.

## Serialized pass and render-state audit

```sh
python3 tools/cakedx_unity_passes.py /path/to/PlagueIncEvolved_Data > passes-local.json
```

This separate extraction enumerates passes, depth/cull settings, blend
factors and color masks, front/back stencil state, material-property
overrides, and stage/keyword references from Unity's serialized shader
descriptors. On the four audited files it read 175 shaders, 357 passes,
and 5,035 stage variant references; all 18,375 recorded keyword indices
resolved to names in the serialized keyword tables. The local report
contains metadata, not copies of shader programs.

The variant references retain original player group and blob indices.
They are **not** yet joined to individual DXBC container hashes or live
Unity selections. Neither metadata coverage nor the intermediate SPIR-V
result replaces a verified Vita Cg/GXP lowering or pixel comparison.
