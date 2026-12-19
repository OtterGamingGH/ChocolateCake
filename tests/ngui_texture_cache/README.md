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
