# NGUI cache performance comparison

The cache still uploads the exact same RGBA pixels and draws in the same
geometry, blending, and painter order. A checked 1 KiB texture-ID hint
avoids a repeated linear scan on warm hits. A collision or stale entry
falls back to the original search; hints do not change which texture is
oldest, when pixels need updating, or how the CPU/GPU blends a widget.

Linux defaults to 13 MiB of retained NGUI texture pixels. This is the
smallest tested whole-MiB budget that eliminates the observed Settings
thrashing: the real scene can need three 4 MiB atlas pages at once, plus
three 256 KiB fonts and other widgets. The old 8 MiB limit repeatedly
discarded pages. Vita AOT also defaults to 13 MiB after the Save/Load
regression below passed. Vita Mono keeps its 8 MiB default. Existing CMake
build directories keep their cached value; set `-DCC_NGUI_TEXTURE_MIB=13`
explicitly when refreshing one. The range is bounded to 8–16 MiB.
The Linux diagnostic switches are `CC_NGUI_TEXTURE_MIB=8` and
`CC_LINEAR_NGUI_TEXTURE_LOOKUP=1`; setting both replays the old policy.
The peak counter tracks cached RGBA payload only, not total process or
GPU memory, guards, or resources pending driver reclamation.

## Reproduce

Use the current repository's Linux renderer built with `CC_PROFILE=1`,
an already prepared matching data pack, and either or both launchable
backends:

```sh
python3 tests/ngui_texture_cache/compare.py /player-directory /fresh-mono-output --backend mono
python3 tests/ngui_texture_cache/compare.py /player-directory /fresh-aot-output --backend aot
```

The runner uses `run.sh --mono` or `run.sh --aot` explicitly. It alternates
old/new order, stores isolated probe profiles, asserts byte-identical actual
Settings framebuffer captures in the first pair, and excludes screenshot
work from later Settings timings. It also executes Classic save/reload.
The six Classic setup images are compared exactly; live gameplay frames
vary across repeat runs of the *same* cache policy, so the script reports
those comparisons rather than requiring identical simulation pixels.

## Measured Linux result

On the exact original-asset pack used by both Linux backends, Settings
rendered 88/88 byte-identical frames in each A/B. Across the complete
Settings route both Mono and dn2cpp AOT showed the same counts:

| NGUI native counter | Old (8 MiB / linear) | New (13 MiB / hints) |
| --- | ---: | ---: |
| Cache slots checked | 205,371 | 12,198 |
| Texture uploads | 552 | 59 |
| Upload bytes | 1,118,265,392 | 17,784,880 |
| Peak cached RGBA bytes | 8,388,608 | 13,588,876 |

For two warmed, capture-free Settings runs per policy on this Linux host,
median wall time was 2.288→1.432 s (Mono) and 2.598→1.268 s (AOT). These are
route timings, including boot, not frames per second. Classic also reached
save/reload on both backends and used about 68–69 MB of NGUI upload bytes,
rather than about 298 MB. Its capture includes a live campaign and its
timing improvement was smaller and more variable.

The affected ARM objects compiled at both cache limits with the pinned
VitaSDK. The 13 MiB Vita AOT default still needs memory high-water
and performance checks on a physical Vita. No hardware FPS claim.

## Classic Save pane regression

On the isolated Vita3K Classic route, the file menu produced the expected
dark RGBA texels on the CPU, but the stock VitaGL upload of the third
1,024×1,024 controller atlas page returned no texture backing. Both shader
routes then showed white panels. Saving and reopening day 9 still worked.
A shader swap alone does not address this failure.

Compare the same Classic Save screen in a Linux reference and a Vita3K
capture, both 960×544. The check tolerates small compositing differences but
does not mistake working text or buttons for correctly drawn pane interiors:

```sh
python3 tests/classic_save_pixels.py Screen-Save.ppm vita-save.png
```

The check passed the Linux reference and rejected both white Vita3K captures.
It is intentionally restricted to the dark-red Classic Save theme; it is
not an all-screen visual-parity test.


On the exact same stock Vita3K Classic route, the 13 MiB build kept the
third page resident. All 110,567 sampled stable pixels across the two
panes matched the Linux reference exactly, versus zero at 8 MiB. It
also saved and reopened day 9, then exited the private input replay
normally after all 116 frames. The release build uses normal controls.
No texture assets, shader math, or drawing order were changed. These
are stock Vita3K results, not a physical-Vita memory high-water test.

## Broad menu working-set sweep

The Save fix's 13 MiB Vita AOT default is unchanged. For diagnosis,
compare 13 and 16 MiB in the **same profiled Linux AOT binary**:

```sh
python3 tests/ngui_texture_cache/menu_sweep.py /path/to/profiled-package \
  /path/to/new-results --budgets 13 16
```

This changes GPU texture-cache capacity only. The optional dirty-only path
is off, and 3D previews, original art, sample modes and input remain
unchanged. The first pair compares each captured frame byte for byte.
Later pairs alternate order without taking screenshots. Upload totals
are for the whole trace, including entering and leaving the menu.

| Actual input route | Uploaded MB at 13 MiB | Uploaded MB at 16 MiB |
| --- | ---: | ---: |
| Switch Settings tabs | 124.48 | 15.61 |
| Change audio volume | 17.78 | 15.61 |
| Toggle Clouds setting | 522.15 | 15.61 |
| Title, Options and Help | 59.79 | 20.40 |
| Help and Guide | 108.41 | 17.71 |
| Classic picker | 22.37 | 22.37 |
| Special picker | 19.75 | 19.75 |
| Cure picker | 36.65 | 22.63 |
| Speed Run picker | 48.10 | 22.89 |
| Official Scenarios | 110.35 | 19.08 |

All 278 captured frames across the ten routes were byte-identical.
Eight routes uploaded fewer bytes, but two pickers did not improve.
The peak cached-payload counter can approach 16 MiB in this configuration;
it is not total GPU or process memory. The upload result isolates
texture churn, not Vita frame rate or stable hardware headroom, and it
is not a reason to raise the shipping default by itself.

## Lossless font-page experiment at the original 13 MiB limit

The capacity sweep also showed why some Settings, Help and Scenarios
traces churn. Three 1024×1024 RGBA controller pages already use 12 MiB;
fonts and other state push the live set beyond 13 MiB. On a smaller
sweep, 14 MiB removed most of this churn in those menus. Cropping empty
bottom rows locally also lowered upload traffic, but changed normalized
UVs and failed exact output (54/278 identical captures), so no cropped
data ships.

The lossless path keeps the texture dimensions and exact texels.
An eligible dynamically revised 256×256 page must have R=G=B for **every**
pixel, including transparent padding. Store the original (L,A) pair in
uncompressed luminance-alpha instead of repeating L in all three RGB
channels. Colored or unsupported pages use the original RGBA path.
Blend, filtering, painter order, geometry, and previews are unchanged.
The cache cap stays 13 MiB; conversion uses a bounded 128 KiB scratch
buffer. This is not a claim about total memory or physical Vita timings.

- Linux: on by default; use `CC_NGUI_LOSSLESS_LA=0` for the control.
- Vita AOT: on by default at 13 MiB. On existing build directories, set
  `-DCC_NGUI_LOSSLESS_LA=ON -DCC_NGUI_TEXTURE_MIB=13` explicitly to refresh
  cached settings. The stock pinned vitaGL path checks the A8L8 descriptor
  and backing before retaining it.

```sh
python3 tests/ngui_texture_cache/test_lossless_la.py
python3 tests/ngui_texture_cache/menu_sweep.py /path/to/profiled-package \
  /path/to/new-results --lossless-la --budgets 13 13
```

Ten real Linux AOT menu routes matched all 275 captured frames with
the format switched off/on at the same cache capacity. Classic Save
and Load pane samples also matched. Full live gameplay frame differences
also occurred in baseline-vs-baseline, so no whole-map pixel identity
is claimed.

Five alternating warm pairs on the same profiled Linux executable and
trace showed:

| Route | Median elapsed, RGBA → LA | Uploaded MB, RGBA → LA |
| --- | ---: | ---: |
| Graphics Settings changes | 1.775 → 1.130 s | 968.32 → 16.08 |
| Official Scenarios browsing | 1.367 → 1.018 s | 507.04 → 27.08 |
| Help and Guide | 0.867 → 0.768 s | 108.41 → 16.79 |
| Settings tabs | 0.766 → 0.667 s | 124.48 → 16.08 |

The Graphics and Scenarios routes got faster in all five pairs, without
a reduction in steady draw counts. The shorter controls were noisier.
These are route times including startup, not whole-game or Vita FPS.

### Stock Vita3K verification

The same normal renderer and matching data were tested with 13 MiB RGBA,
16 MiB RGBA, and 13 MiB lossless LA; only the private replay fixture
included profiling hooks. At 13 MiB, the lossless format eliminated all
144 warmed Clouds texture uploads and evictions (232,783,872 bytes to zero).
The Guide suffix went from 91 to 36 uploads, or 86,063,048 to 10,827,720
bytes. The capped peak was 13 MiB, with 12 confirmed A8L8 uploads and no
format fallbacks in the Guide replay.

Both settled 960×544 captures matched the visually correct 16 MiB control
pixel-for-pixel. The ordinary 13 MiB run had missing Guide backplates; the
lossless run restored them. On the Guide's static region, 283,997 of
283,998 pixels matched the reference Linux image exactly, and the remaining
pixel differed by at most four channel steps. No 3D settings changed.
These are asset uploads and capture results, not physical Vita FPS.

### Why the separate shader experiments remain separate

The open NGUI pair currently bypasses the static geometry VBO cache. Its
synthetic parity test alone does not establish a performance win. The
open launch and NV12 fixtures do not establish full-game pixel parity or a
timing improvement, and the terrain alternative adds a second mesh.
Those shader experiments, profiler instrumentation, and replay inputs
are not enabled by these menu defaults.

## Short-lived, upload-cost-aware eviction

The Linux and Vita AOT renderers keep the 13 MiB cap. The separate Vita
Mono path keeps its existing policy. Ordinary least-recently-used eviction
still applies until a previously evicted atlas (at least 1 MiB) returns
within 80 texture requests. An eight-entry history detects that working
set churn without retaining pixel data. For the next 160 requests, if
ordinary eviction would remove a large texture, the cache weighs the
reupload cost against recency. Nothing changes the source texels, shader
state, texture filtering, draw order or controller prefab.

In the same profiled Linux Mono renderer, the eager-rebuild experiment
for unchanged UI geometry did not improve process CPU and was not used.
The final texture policy matched all 259 captured frames across Title,
Single Player, Guide, Classic and Cure picker, Official Scenarios, the
paused campaign HUD, and Settings. The long Single Player replay
(`C` followed by 96 `DU` pairs) used 464.35 MB → 193.88 MB in texture
uploads (58.2% less). Peak tracked texture payload stayed 13,630,492
bytes. Four alternating capture-free pairs reduced median process CPU
from 4.381 s to 3.843 s. The number of uploads rose because more of them
were small; upload counts alone would obscure the improvement.

For a matched A/B use the Linux profiled build and the same original
data. Set `CC_NGUI_ADAPTIVE_CACHE=0` only for the LRU control, and
`CC_NGUI_TEXTURE_MIB=13 CC_NGUI_LOSSLESS_LA=1` for both. Compare the
`tex_bytes` and `peak_cache_bytes` fields in the final texture totals.
Set `CC_PROFILE_NO_CAPTURES=1` for timings; omit it for pixel comparison.
These are route CPU and transfer-byte measurements, not Vita FPS.

### Original engine reference

Read-only inspection used the matching Windows Unity 6000.3.21f1
mono x64 runner with its [official debug symbols](https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/windows/develop/debugging/instructions).
The native Mesh path separates changing a vertex channel from uploading
the mesh, and the original NGUI panel flags affected draw calls when
widget geometry reports a change. The native blit entry dispatches an
image-filter pass using material state. These are useful implementation
references, not an official Steam frame comparison. No Unity binary,
symbols, disassembly, or game textures are part of this source change.
