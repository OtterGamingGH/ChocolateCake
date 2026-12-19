# v2 implementation and acceptance status

Baseline: public `8b8e2b6`, audited against the nine original workbooks in
[`ChocolateCake_Individual_Guides_v2.zip`](ChocolateCake_Individual_Guides_v2.zip).
A row number refers to the worksheet named for its workbook. Each work item has
one entry; results from the asset/codec follow-up are called out explicitly.

- **Implemented**: working implementation verified for the stated scope.
- **Partial**: some work landed; read the limitation before relying on it.
- **Open**: no verified implementation of that requirement.
- A compile, offline translation, Linux smoke, Vita3K fixture, and physical
  Vita run are different kinds of evidence. No physical-Vita FPS, audio,
  rendering parity, original Unity tick parity, or full route coverage is
  inferred across those boundaries.

## dn2cpp

| Row | Work item | Status / implementation evidence and missing gate |
|---|---|---|
| 4 | Inventory | **Implemented for staged assemblies.** [Zero-gap and warning reports](DN2CPP.md#combined-zero-gap-measurement) distinguish emission and unresolved-reflection warnings. Not a complete gameplay/runtime API inventory. |
| 5 | Host compiler | **Implemented.** [Full C++ emission](DN2CPP.md#full-c-emission), [ARM ABI fixtures](tests/dn2cpp_vita_fixture/), Linux and Vita link. Comprehensive source-map validation is not shown. |
| 6 | Runtime bridge | **Partial.** [Platform, collection, and native-call checks](DN2CPP.md) and [launcher routes](AOT-LAUNCHER.md) exercise specific methods; not all exceptions, delegates, dynamic generics, GC or Unity behavior across content. |
| 7 | AOT integration | **Implemented through stock title / tested Classic path.** [AOT launcher](AOT-LAUNCHER.md#vita) documents emitted native dispatch, matching pack, and isolated Classic run; full Vita routes remain unverified. |
| 8 | Hot-path optimization | **Partial.** [Matched Linux Classic smoke](AOT-LAUNCHER.md#matched-linux-classic-smoke) records frame timings, but no per-hot-call allocation differential or console timings. |
| 9 | Seeded original-game tick parity | **Open.** [Campaign/save checks](tests/campaign.cs) are port-side; no original PC per-tick lethality/Cure/RNG differential. |

## CakeDX

| Row | Work item | Status / implementation evidence and missing gate |
|---|---|---|
| 4 | DXBC inventory | **Partial.** [DXBC counts and serialized pass audit](CAKEDX.md) enumerate 357 passes, render states, and 5,035 variant references. No proof of the exact selected Unity passes or a complete blob-to-DXBC hash mapping. |
| 5 | DXBC frontend | **Partial.** [Offline SPIR-V conversion](CAKEDX.md) validates inventory conversion and selected bindings; no broad pixel-level DXBC differential. |
| 6 | Automatic Vita Cg lowering | **Open.** [Open NGUI GXP](tests/shader_portability/ngui_tint/PAIR.md) starts from vitaGL Cg, not translated Unity DXBC. |
| 7 | PC production Cg manifest | **Partial.** [DXBC audit output](CAKEDX.md) and [open-launch inputs](tests/open_launch_shader/README.md) are separate; no full Unity-derived Cg pipeline manifest. |
| 8 | Compiler prerequisite | **Implemented for current Vita startup.** [Requirements](AOT-LAUNCHER.md#vita) and [guard](vita/main.c); no proprietary runtime compiler bundled. |
| 9 | Compile every required variant before gameplay | **Partial.** [First-boot open launch pair](tests/open_launch_shader/README.md) and existing fixed-function warmup; no complete Unity pass set. |
| 10 | Progress and resume | **Partial.** Open launch saves valid stages atomically and repairs one damaged stage ([fixture](tests/open_launch_shader/replay-vita3k.sh)); no all-variant progress/checkpoint UI. |
| 11 | Persistent GXP cache | **Partial.** [Open-launch key and validation](tests/open_launch_shader/README.md) applies to scoped route. No evidence that all required shader variants avoid warm compiles. |
| 12 | Failure handling | **Partial.** Scoped cache rejects bad entries and reports invalid pairing ([host/replay](tests/open_launch_shader/)); arbitrary required Unity passes have no compiler/link path. |
| 13 | GXM state restoration | **Partial.** [NGUI](tests/open_ngui_integration/) and [terrain](tests/open_terrain_integration/) validate specific state/layout routes; no complete stencil/depth/blend equivalence suite. |
| 14 | Compiler cleanup | **Partial.** [Open-launch cache implementation](vita/open_launch_cache.cpp) bounds/test-compiles stages; no physical compiler allocation audit across gameplay. |
| 15 | Linux import of Vita GXP cache | **Partial.** [Offline Vita3K translation/replay](tests/shader_portability/README.md), not a physical-Vita cache exported into the everyday Linux renderer. |
| 16 | Original render parity | **Open.** No combined original/HW comparison of ocean, clouds, bubbles, particle passes, masks, and fades. |
| 17 | Optional PC compiler | **Partial.** [Exact pinned NGUI pair](tests/shader_portability/ngui_tint/PAIR.md) plus [terrain integration](tests/open_terrain_integration/), not production coverage or physical validation. |
| 18 | License audit | **Partial.** [Contributor guidance](AGENTS.md) and existing third-party notices; full GPL-version and renderer per-file audit not accepted. |

## CakeTex

| Row | Work item | Status / implementation evidence and missing gate |
|---|---|---|
| 4 | Texture inventory | **Partial.** [Source inventory](tools/caketex_sources.py) covers 711 original serialized textures and targets, 103 resolved Sprite links, and seven pinned NGUI atlases. [Cooked verifier](tools/caketex_stage.py) validates 30 layouts; 44 unresolved material links, some cooked containers, unverified semantics, and actual alpha-bearing pixels remain open. |
| 5 | Encode candidates | **Partial.** RGBA8888/RGBA4444/BC3 have [offline tests](tests/test_caketex.py); PVRTC and native tiled/mipped layout unverified. |
| 6 | Quality scores | **Partial.** [Composited alpha, edge and seam tests](CAKECODEC.md); representative assets only, no full decision/manual override review. |
| 7 | Protect data textures | **Implemented for covered UI and ID assets.** [Policy fixture](tests/test_cakecodec.py) rejects lossy substitutions; [CakeArchive](CAKEARCHIVE.md) restores exact ZIP bytes. [Source role inventory](tools/caketex_sources.py) conservatively protects observed font/atlas/possible mask roles, not an exhaustive runtime classification. |
| 8 | GPU-native packing | **Open.** No verified native mip/swizzle pipeline or direct uploads of all chosen candidates. Lossless transfer XZ/GZIP does not reduce GPU residency. |
| 9 | Format choice | **Partial.** [Offline policy](CAKETEX.md) retains source when thresholds fail; no visual acceptance at Vita zoom extremes. |
| 10 | Runtime cache | **Partial.** [Widget texture cache](vita/graphics.c) is bounded; no general content-addressed cross-asset deduplication/ref counts, asynchronous uploads, or hardware memory/load result. |

## CakeAudio

| Row | Work item | Status / implementation evidence and missing gate |
|---|---|---|
| 4 | Inventory | **Partial.** [Original serialized metadata scan](tools/cakeaudio_sources.py) identifies 163 AudioClip records, one serialized AudioSource, and no serialized mixer groups. [CakeCodec](tools/cakecodec.py) verifies all 18 staged files, frame counts, routes, and boundary loops. Dynamic mixer bindings and original numeric loop points remain unverified. |
| 5 | Codec candidates | **Partial.** [Bounded FLAC/Vorbis/IMA ADPCM fixtures](tests/test_cakecodec.py); ATRAC9 lacks a validated encoder recipe, no native decoder switch. |
| 6 | Quality decision | **Partial.** [Audio report](CAKECODEC.md) records channel SNR, transient and signed seam, FFT energy-band and stereo balance/width diagnostics. Requires listening on Vita for a shipping switch. |
| 7 | Streaming | **Implemented for existing PCM.** [Separate read worker and bounded ring](vita/audio_stream.inc), [stress tests](tests/audio.sh); hardware under heavy load and compressed decoder workers remain unverified. |
| 8 | Mixer | **Partial.** [Voice pool, fades and limiter](vita/audio.c), [PCM differential](tests/audio_mix.sh); no full Unity pitch/spatialization and mixer parity. |
| 9 | Native output | **Partial.** [Dedicated pump](vita/audio_device.inc), [host fault tests](tests/audio_device.sh); physical-Vita crackle remains an open gate. |
| 10 | Optimize | **Partial.** [Preload effects, touched spans and exact limiter](vita/audio_mix.inc) with differential tests; no benchmarked NEON or native codec gain on console. |

## CakeUI

| Row | Work item | Status / implementation evidence and missing gate |
|---|---|---|
| 4 | Profile | **Partial.** [Native counters](vita/profile.c) cover frame phases, geometry uploads, render draws, and NGUI cache checks/residency. [Linux paired route](tests/ngui_texture_cache/) measured 98% fewer Settings texture-upload bytes with unchanged captures. Per-panel console timings remain open. |
| 5 | Dirty propagation | **Partial.** [Original renderer](runtime/NguiMenu.cs) and [lifecycle test](tests/ui_lifecycle.sh); [Front-end Settings gating](tests/NGUI-DIRTY.md) is verified in Linux AOT for no-op inputs, but does not implement exhaustive per-widget invalidation. |
| 6 | Persistent geometry | **Partial.** [Bounded retained exact repeated batches](vita/ngui_geometry.inc) and [pixel differential](tests/ngui_geometry.c); no fine-grained dirty ranges for all widgets/assets. |
| 7 | Batching | **Partial.** [Draw path](runtime/NguiMenu.cs) preserves order; no general cross-widget reorder-free batch reduction measured on physical Vita. |
| 8 | Fonts | **Partial.** [Original/runtime font bridge](runtime/RuntimeFont.cs), [native font](vita/font.c); no complete all-localization glyph-atlas/text mesh invalidation verification. |
| 9 | Lifecycle | **Partial.** [Lifecycle fixture](tests/ui_lifecycle.sh) tests specific state/callback ordering; all dynamic panels/tweens still need verification. |
| 10 | Regression/performance | **Partial.** [Launcher capture/routes evidence](AOT-LAUNCHER.md) compares port modes. No full control-by-control comparison with original Unity or measured 60 FPS on console. |

## CakeGXM

| Row | Work item | Status / implementation evidence and missing gate |
|---|---|---|
| 4 | API/dependency inventory | **Partial.** [Vita3K translation proof](tests/shader_portability/README.md) and [Vita graphics](vita/graphics.c) show exact integration points; not full API/per-file-license coverage. |
| 5 | Host memory bridge | **Open.** Stock emulator manages guest memory; no standalone host GXM handles or sync/lifetime test suite. |
| 6 | Extracted backend | **Open.** [Offline GXP-to-GLSL check](tests/shader_portability/check_vita3k.sh) invokes stock Vita3K; no extracted Vulkan adapter/physical cache import. |
| 7 | Texture/target fixtures | **Partial.** [RGBA/video fixtures](tests/open_launch_shader/) and [terrain](tests/open_terrain_integration/) cover bounded cases, not general compressed formats/stencil/hardware. |
| 8 | Shared renderer | **Partial.** [Common graphics code](vita/graphics.c) compiles for host and Vita but host native GL is not the proposed GXM adapter. |
| 9 | Hardware GXM command capture/replay | **Open.** [Frame probes](tests/render.sh) aren't serialized hardware commands. |
| 10 | Validation | **Partial.** [Documented Vita3K and Mesa limits](tests/shader_portability/README.md); no hardware/WINE/RenderDoc comparison of complete renderer. |

## CakePack

| Row | Work item | Status / implementation evidence and missing gate |
|---|---|---|
| 4 | Original extraction | **Partial.** [Stage pipeline](tools/stage.sh) and [prefab exporter](tools/prefabs.py) read actual inputs and stable IDs; no complete dependency/resolution proof for all game paths. |
| 5 | Binary formats | **Partial.** [Compact prefab/index exporter](linux/compact.py), [matching size and manifest](tools/vita_package.py); no full object-graph mesh/material/tween round-trip suite. |
| 6 | Preprocess | **Partial.** [Stage/CakePatch](tools/cakepatch/) records reproducible call/input recipe; DXBC/GPU texture/audio selection not integrated into default packed runtime. |
| 7 | Pack and validate | **Partial.** [Hash manifests](tools/vita_package.py), [local first install](tools/cakepatch/), [lossless transfer](CAKEARCHIVE.md); proposed aligned random-access GPU pack isn't implemented. |
| 8 | Load async | **Partial.** [Audio streaming](vita/audio_stream.inc), [texture cache](vita/graphics.c) and [measured startup](AOT-LAUNCHER.md#startup-measurement); no generalized async asset loader. |
| 9 | Distribution | **Implemented.** [CakePatch first install](tools/cakepatch/) uses owned original PC files, creates complete matching Evolved data and requires the launcher pack ID. [Vita3K fresh pack at title](AOT-LAUNCHER.md#vita); released source contains no original game data. |

## CakeProfiler

| Row | Work item | Status / implementation evidence and missing gate |
|---|---|---|
| 4 | Scoped CPU phases | **Partial.** [Profile implementation](vita/profile.c) and [sample tests](tests/profile_samples.sh) expose phases; not an exhaustive nested inclusive/exclusive per-script trace. |
| 5 | GPU completion | **Partial.** [Draw and swap phases](vita/graphics.c), [baseline timing notes](AOT-LAUNCHER.md); CPU timing is not a GPU fence/completion trace. |
| 6 | Memory | **Partial.** [Profile counters](vita/profile.c) and [physical-Vita checklist](HARDWARE.md); missing per-scene console allocation/GC highest-water evidence. |
| 7 | Audio | **Partial.** [Pump timing and underruns](vita/audio_device.inc), [reader accounting](vita/audio_stream.inc); no console codec time or full underrun trace. |
| 8 | Export | **Implemented for 60-frame windows.** [CakeProfiler CSV and JSON](tools/cakeprof.py) labels mixed-scene samples and keeps per-window percentiles explicit. No profiler-overhead measurement, per-event export, or overlay. |
| 9 | Benchmarks | **Partial.** [Median/p95 and matched Linux Classic timings](AOT-LAUNCHER.md#matched-linux-classic-smoke) are not comparable physical Vita traces. The [longer Classic and Cure routes](tests/campaign_playtest.py) verify actual in-game continuation and saves without establishing seeded original-Unity parity. |

## Runtime and map

| Row | Work item | Status / implementation evidence and missing gate |
|---|---|---|
| 4 | Threading | **Partial.** Dedicated [audio reader](vita/audio_stream.inc) and pump preserve main-thread state; no general off-thread geometry/I/O performance acceptance. |
| 5 | Optional CPU core | **Partial.** [Audio affinity fallback](vita/audio.c) and AOT build without mandatory core; need physical three-core/CapUnlocker comparison. |
| 6 | World map | **Partial.** [Country VBOs and cached terrain](vita/graphics.c), [water checks](tests/water.py), [lit candidate](tests/open_terrain_integration/). No original zoom/color capture comparison or verified GPU ID palette throughout. |
| 7 | Particles | **Partial.** [Flow/world marker batching and retained sheets](vita/graphics.c), [vehicle assets](vita/vehicles.inc), [bubbles fixture](tests/bubbles.py); no broad prefab particle replay and physical-Vita allocation/pixel proof. |
| 8 | Simulation | **Open.** [Campaign fixtures](tests/campaign.cs) don't compare original seeded PC tick order, RNG, cure and lethality independently. |
| 9 | NEON math | **Open.** No sample-exact NEON-vs-scalar performance measurement on physical Vita. |
| 10 | Licensing | **Partial.** [Readme](README.md) and [build notices](vita/build.sh) preserve original restrictions and existing licenses; full corresponding-source/GPL compatibility sign-off unresolved. |
