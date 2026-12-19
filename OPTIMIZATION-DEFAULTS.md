# Which optimization switches belong in a release

Use the quality-preserving, release-tested path without asking the player
to configure it. Keep profiling and comparison controls separate.

| Switch or path | Default decision and evidence |
|---|---|
| Retained panel layer, NGUI VBO geometry cache, texture residency hint | Keep enabled. The flip switches `CC_DIRECT_UI`, `CC_DIRECT_NGUI_GEOMETRY`, and `CC_LINEAR_NGUI_TEXTURE_LOOKUP` disable the fast path for comparison; they are not optimizations. |
| Front-end Settings dirty-only presentation | Enable for the verified front-end states; do not extend to paused gameplay or animated menus. [Linux evidence](tests/NGUI-DIRTY.md) compared visible ticks rather than raw swaps. |
| `CC_NGUI_TEXTURE_MIB`, `CC_NGUI_LOSSLESS_LA` | Default to lossless grayscale+alpha at the tested 13 MiB Vita AOT budget. Format/backing checks retain the correct RGBA fallback. [Linux and Vita3K evidence](tests/ngui_texture_cache/README.md) includes actual game captures. |
| `CC_OPEN_LAUNCH_INPUTS` | Keep as a prepared-input alternate renderer. A 522,240-pixel synthetic RGBA desktop replay passed; separate Vita3K fixtures verified dispatch and cache repair. No whole-game pixel parity or net startup gain was established with the alternate. The normal build already uses the pinned vitaGL cache and still needs the runtime shader compiler. |
| `CC_OPEN_NV12` | Keep experimental. Two-plane BT.601 synthetic dispatch/link succeeded, but did not prove intro pixels, cadence, audio sync, or runtime speed. |
| `CC_OPEN_NGUI_INPUTS` | Keep experimental. The pinned shader pair matched 16 samples in an independent hosted synthetic capture. Its legacy NGUI route sends client geometry rather than using the stock VBO cache. This is a portability proof, not a production menu accelerator. |
| `CC_OPEN_TERRAIN` | Keep experimental. Synthetic tint/upload and state checks passed; it duplicates up to about 5.2 MB of geometry, colors, and Lambert data, and lacks whole-game fidelity/performance proof. |
| `CC_OPEN_SOLID_GXP` | Keep experimental. Pinned synthetic draw dispatch is not actual crosshair/menu parity or a frame-time result. |
| CakeTex/CakeAudio and CakeArchive | Keep in the local tooling. Texture/audio scorers do not establish native storage or decoding parity. [CakeArchive](CAKEARCHIVE.md) restores the original ZIP exactly, but the Vita/CakePatch do not consume its transfer format directly. Do not substitute it for install data or automatically transcode runtime assets. |
| `CC_PROFILE`, `CC_MATRIX_TEST`, trace flags, `CC_FIXED_PREVIEW` | Measurement or comparison controls, not gameplay optimizations. Leave off in standard builds. |

## Whole-page revision upload caution

Pinned vitaGL's `glTexSubImage2D` reuses a complete texture's storage
unless the texture has been used recently enough to need copy-on-write.
In that case it copies the old allocation before uploading the new
pixels. A full `glTexImage2D` replaces the allocation every time. Neither
is inherently faster under all workloads. Do not enable the dependency's
texture speedhack to force in-place writes on textures the GPU may
still be sampling. Measure first upload, repeated revisions and
allocation failure separately before switching ordinary RGBA revisions.

## Rejected geometry-cache expansion

A separate experiment kept the same draw order and tried retaining larger
byte-identical batches and aging out stale VBOs. It matched 275/275 captured
Linux menu frames, plus the full settled Vita3K Clouds, Guide, and Official
Scenarios captures in a matched emulator replay. The warmed Vita3K
Scenarios route sent 866,560 → 272,640 client geometry bytes, but the
alternating Linux AOT render stress did not show a repeatable CPU gain.
The combined policy won only two of five pairs in each of Graphics, Cure,
and Scenarios. Those timing runs overlapped a cross-build, so do not treat
small shifts as precise slowdowns. Keep the existing default geometry cache.
