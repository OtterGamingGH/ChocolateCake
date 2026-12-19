# Remaining menu hotspots after Fast Menus

## Confirmed duplicate rendering: Title and Single Player

For the supported imported-title path, native `cc_menu` paints a legacy
precomposited 960×544 picture, then `NguiMenu.Present` calls
`Platform.OriginalTitle()` and covers it with an opaque full-screen
background before submitting the original widgets. On focus changes,
the legacy pass first copies/recomposes the CPU image and updates the
whole 2,088,960-byte texture. On a Title/Single Player round trip,
the one-page cache also inflates roughly 6.4 MB of legacy surface
and cards each time the page changes.

A Linux AOT diagnostic relink ran the real game and exact Fast Menus
data with the stock 13 MiB/lossless menu texture policy. The comparison
skipped only the legacy precomposite in both known-good imported pages;
it kept the real background, pane draw, input, and menu sounds. It made
no change to 3D, NGUI assets, or menu styling. This is diagnostic work,
not a new package or a production fallback policy.

| Route | Total legacy background upload, before → after | Median route process CPU, before → after |
|---|---:|---:|
| Title, 128 alternating focus inputs | 269,475,840 → 0 bytes | 2.084 → 1.414 s |
| Single Player, 128 alternating focus inputs | 271,564,800 → 0 bytes | 3.155 → 2.236 s |
| 30 Title / Single Player round trips | 127,426,560 → 0 bytes | 1.984 → 1.295 s |

Each route improved in all four alternating warm CPU pairs, without
pixel capture in those timed trials. The round trips also went from
390,082,800 bytes of legacy inflated output to zero. A separate capture
pair per route matched **190/190** visible Linux frames: Title, Single
Player, their round trips, Help/Guide return, Classic and Cure picker
focus, and Official Scenarios. Keep the legacy fallback for missing
original assets or an unavailable opaque background in any production
implementation. Neither these timings nor a software emulator establishes
physical Vita FPS.

The long traces are `DU`×64, `C` then `DU`×64, and `CB`×30 with
the launcher’s actual `--trace` input driver. Keep the same executable,
data and renderer in both arms. Count bytes around the native cached
background call, decoded bytes around the selected page's gzread loop,
and child user+system CPU separately. The structural check is that both
legacy byte totals become zero while normal menu flow and visible pixels
match, not whether one particular host elapsed time improves.

## Repeated asset I/O when moving picker focus

The active specimen state is one entry. Toggling between two Classic
or Cure choices repeatedly opens and reads the same two files, expands
and uploads the relief texture, and recomputes the loaded normals.
This is asset loading on selection changes, distinct from the spinning
model's drawing cost. A separate diagnostic with `CC_TRACE`-style input
(the Linux launcher's `--trace` option) alternated the first two picker
rows 250 times: 251 model loads including first entry, for about 370 MB
of repeated file payload and 251 1 MiB relief uploads on either picker.
Native cumulative load scopes, which include texture submission and
normal preparation, measured 1.22 s for Classic and 1.14 s for Cure on
the host. An idle Classic run presented repeatedly but loaded its model
only once. OS caching means the repeated file payload is not a measure
of physical storage reads. This is a focus-change hitch candidate,
not an explanation for all slow menus or steady-state physical Vita FPS.

A quality-preserving next test is a bounded recently-used asset cache
at the load boundary, holding model contents, texture filtering, shadows,
and animation unchanged. Validate RAM/GPU memory and frame times on
the target before changing defaults.

## Background fix acceptance

The native launcher's production path now defers the legacy draw until
the first widget submission or presentation. A successfully backed
opaque imported background cancels it. If the original is unavailable,
the existing legacy surface is still drawn before widgets. This does
not change the external data, save layout, or managed NGUI renderer.

Compare separately built Linux AOT packages with the same data:

```sh
python3 tests/menu_hotspots_compare.py /old/package /new/package /new/results
```

The production path matched all 190 controlled Linux captures. A
private same-size invalid original background also exercised the legacy
fallback: all 11 captured Title/Single Player frames matched the old
renderer when both had the same unavailable original background.
The normal native Vita3K candidate reached the original title and
matched the prior 960×544 title exactly.

## Picker fix acceptance

The Vita and external Linux renderer now retains the two most recent
specimen assets rather than rendered frames. CPU storage sizes come from
the validated vertex and index counts; the cache has at most two 1 MiB
GPU relief textures. Texture and geometry are not published in the cache
until the load and allocation succeed. A memory-pressure retry can drop
the prior slot. The original lighting and animation still render on each
ordinary frame. The desktop custom shader path retains one entry.

The real Linux AOT replay against the background-only build matched all
168 captures across Classic and Cure alternating focus, Classic and
Special three-choice eviction, and the 2D Guide control. For 150
alternating focus inputs, Classic and Cure both went from 151 loads
(including initial entry) to two. The three-choice Classic stress went
from 101 to 52 loads. CPU timings varied; this establishes eliminated
loads, not a whole-route frame-rate or physical-Vita gain.

```sh
python3 tests/test_picker_asset_cache.py
python3 tests/menu_hotspots_compare.py --picker /background-fix/package /both-fixes/package /new/picker-results
```
