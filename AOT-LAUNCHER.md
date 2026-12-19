# Primary AOT launcher (experimental)

AOT is the primary development target. The current native build reaches the
real title on Vita3K and starts a Classic campaign in a private replay build.
Keep the previous Mono VPK for rollback; physical Vita is still unverified.

Start with the exact pins and compiler patches in [DN2CPP.md](DN2CPP.md).
Point `PC_DATA` at the matching local installation's `PlagueIncEvolved_Data`
folder. Keep the Mono stage and generated code outside this checkout:

```sh
bash tools/stage.sh "$PC_DATA" /path/to/mono-stage
bash tools/stage-dn2cpp.sh /path/to/mono-stage /path/to/aot-stage
bash tools/dn2cpp.sh /path/to/aot-stage /path/to/generated emit
```

## Linux

The experimental executable uses the real SDL/OpenGL player, its external
data validation, the typed AOT native-call adapters, and the same local
PlagueExternal export table. The wrapper only intercepts the exact local
PlagueExternal import, not Steam, system libraries, or search policy.

```sh
bash linux/build-aot.sh /path/to/mono-stage /path/to/generated \
  /path/to/radical /path/to/patched-dn2cpp /path/to/aot-build
```

To test against a separately verified Linux package, use its `run.sh` (from
this source revision) with valid external data and point it at the built ELF:

```sh
CC_AOT_PLAYER=/path/to/aot-build/build/player-aot ./run.sh --aot --probe
```

When a `player-aot` is installed next to `run.sh`, it takes precedence.
`./run.sh --mono` explicitly selects the prior backend. AOT uses a distinct
profile directory and never retries a failed run using Mono. Both probes
use fresh profiles. Native build dependencies are SDL2, libGL, libcurl, zlib,
CMake, Ninja, GCC and the pinned code/runtime inputs. For nonstandard host
prefixes, supply `CC_AOT_HOST_CPPFLAGS` and `CC_AOT_HOST_LIBS`.

## Vita

`vita/aot` builds an experimental ELF. It shares the
original data checks, graphics and native input, while bypassing the **Mono
runtime only**, not the platform shader prerequisite. Test with VitaSDK and
the usual build libraries from `vita/build.sh`, in a separate build directory:

```sh
cmake -S vita/aot -B /path/to/vita-aot-build -G Ninja \
  -DSTAGE=/path/to/mono-stage -DCAKE_TOOLCHAIN=/path/to/vita-toolchain \
  -DGENERATED=/path/to/generated -DDN2CPP_ROOT=/path/to/patched-dn2cpp \
  -DDN2CPP_VITA_CMAKE=/path/to/radical/runtime/dn2cpp/dn2cpp_vita.cmake
cmake --build /path/to/vita-aot-build --parallel 3
bash vita/aot/package.sh "$PWD" /path/to/vita-aot-build \
  /path/to/mono-stage /path/to/new-aot-startup-test
```

The Linux host smoke ran a synthetic compiled Player through the real SDL
launcher and passed UTF-8 argument/status and typed drawing-array calls. The
Vita cross-build compiled the launcher and native bridge objects, and the
separate Vita3K fixtures verified ABI behavior. Neither substitutes for a
full-game boot. Classic and Xenolith save/reload still pass in rebuilt Mono.

Do not replace a working Vita installation with an untested build. The
shader module needed by the fixed-function game is still separate. All 26
ChocolateCake-specific internal call names in the measured emitted player
have host registrations; Unity/CoreLib runtime behavior and original menu
callbacks still need actual boot and gameplay tests.

The standard ARM AOT test VPK uses the original `CHOC00001` launcher ID, so
installing it replaces that bubble. The AOT executable uses a separate
`ux0:data/ChocolateCake/AOT` save/settings directory while using the original
matched `ux0:data/Evolved` assets. The standard VPK has ordinary controls
and no replay code. It passed a stock Vita3K title boot and external data
validation with a separately installed compiler module. The compiler stays
out of the package. A separately built input replay reached Classic's original
country selection, loaded the in-game NGUI HUD, and started Bacteria in
Algeria. The in-game calendar advanced, the map showed one infected,
and the replay accepted the original infection bonus input. With llvmpipe,
the same fixture opened Evolution, saved and quit on day 9, reloaded day 9,
and ran through its last scripted input. The restored map reported two
infected. It did not establish general emulator stability: the host reported
recoverable errors. The earlier 8 MiB NGUI cache also drew white Save
panes with both shader paths after a texture upload failed. The AOT
default now retains 13 MiB: on the same stock Vita3K route, both panes
matched the sampled Linux pixels and day-nine save/reload passed again.
Physical Vita compatibility and performance are still unverified.

### Startup measurement

In stock Vita3K with its OpenGL software-rendered test setup and matching
game data, one cold run per build measured:

| Build | Runtime boot to title | Runtime game scene setup |
| --- | ---: | ---: |
| Older Mono 01.25 | 101.0 s | 58.6 s |
| Standard AOT 01.25 | 8.1 s | 0.86 s |

Scene setup is the interval from managed startup of `level0.bin` to the
log marker for 16,535 loaded scene objects and confirmed original controller.
Title captures at 960×544 matched exactly for 522,232 of 522,240 pixels;
the other eight changed by at most one 8-bit channel value. This compares
two complete builds, not a controlled single-variable test of the runtime.
The separate Classic replay still showed stalls up to 22.4 s, so startup
improvement does not imply an in-game frame-rate improvement. No hardware
performance number is available.

To collect comparable hardware diagnostics, stage managed code for both
backends with `CC_PROFILE=1` so it emits the managed phase calls, and keep
that data and its launcher together. Build AOT with `-DCC_PROFILE=ON` and
Mono with `CC_PROFILE=1`. Both report `PROFILE` lines
every 60 frames in `ux0:data/ChocolateCake/runtime.log`. Use the same Vita,
clock settings, data pack, and actions; separate title/menu from campaign.
Compare poll latency, completed app swaps and inter-swap cadence separately.
A poll is not a displayed frame. Use continuous, matched input/render
routes for swap cadence; idle and mixed-scene windows do not tell you
the active menu's FPS. Also compare NGUI work, draw/texture activity, and
audio starvation. Save each log before starting the other build. These builds are for measurement only;
the option is off by default.

An opt-in launch-picture compiler and persistent cache is available to either
runtime. Use `-DCC_OPEN_LAUNCH_INPUTS=/path/to/open-inputs` for the AOT CMake
build. See [shader fixture scope and preparation](tests/open_launch_shader/README.md).
The real game still needs its separate fixed-function shader compiler.

## First full Linux AOT run

The complete native ELF linked without Mono and booted the real game title.
It loaded the original scene and menu prefabs, connected the local
single-player plugin, and passed the audio settings trace (master, music and
effects moved to 90%). In a same-data comparison with the Mono build, five
captures matched exactly and each of the other eight differed by one 8-bit
channel step at most.

The Classic probe reached name entry, country selection, and the original
in-game HUD, then stopped at campaign start. Reflection could not invoke
eight country setters, and the XML serializer could not find the event
constructor. The AOT staging tool now emits a narrow preserve list for those
setters and the event schema. That list measured 51,951 accepted bodies with
zero compiler gaps. The subsequent Linux build passed Settings, but Classic
and Xenolith failed when the serializer did not see `XmlIgnore` on a
runtime-only field despite its type name being listed in metadata. The
AOT staging tool now also generates a private metadata anchor for the seven
XML attributes declared on the schema. The emitted compiler metadata now
contains the ignored field's attribute factory and the original XML root's
attribute. That intermediate Linux build still stopped on a missing
`XmlArrayAttribute` constructor body. The next stage also roots the seven
declared attribute constructors and the setters used in their named
arguments; emitted factories now call the retained constructors directly.
That link passed Settings but found a later failure: the serializer tried
to read public `NotSerialized` reflection handles in the event model. The
private AOT input now marks those four existing exclusions explicitly with
`XmlIgnore`. The Mono input, authored XML, and game rules are unchanged.
`tests/dn2cpp_xml_stage.sh` checks the scoped rewrite without game assets.
With that fix and [the flat-array reflection constructor patch](DN2CPP.md),
native AOT reached actual Linux gameplay in Classic and Xenolith. The
Xenolith probe registered two impacts and two evolutions. The intermediate
Linux build passed 32 of 35 routes; save/load, overwrite, and saved-quit
were the failures. The first observed save blocker was an unretained country property
accessor. The newer staging pass roots the properties that the original
save serializer reads and writes. The linked Linux native AOT build passed
Classic day 9 and Xenolith day 3 save/reload with the original format and
no Mono fallback. The full retest passed all 35 routes, including save/load,
overwrite, saved-quit, and setup/back for 36 official scenarios. These
are native Linux results, not full Vita3K or physical Vita campaign results.

### Matched Linux Classic smoke

We ran `run.sh --mono --probe` and `run.sh --aot --probe` on the same
software-rendered Linux host, with one warmup each and three timed runs
per build in alternating order. Each run started a fresh save profile,
used the same external data and replay inputs, and passed the save/reload
check. Wall-clock medians from process launch:

| Build | Title | Started campaign | Save and reload marker |
| --- | ---: | ---: | ---: |
| Mono | 0.74 s | 1.95 s | 4.36 s |
| AOT | 0.50 s | 1.69 s | 5.43 s |

AOT reached the title sooner but took longer to complete this particular
save/reload replay. This trace also renders captures and performs disk I/O.
It does not measure typical gameplay FPS or isolate the save routine.

### Longer gameplay routes and log export

Run `python3 tests/campaign_playtest.py /path/to/linux/run.sh --backend aot
--out /path/to/new-report` (as one command, with the matched data and
`CC_AOT_PLAYER` set). It runs actual Classic and Cure input routes in fresh
profiles without frame readback, asserts that the game saved and reopened
the same day and mode, and preserves each log and a JSON report. Use
`--backend mono` for the older launcher or `--mode Classic` for one route.

The extended Classic Linux AOT route started in Algeria, accepted infection
and DNA inputs, evolved Nausea, and saved and loaded on day 170. The separate
Cure route returned to the Cure map after a day 43 save and reload. These are
route checks, not a proof of matching simulation RNG, all mechanics, or
win/loss rules.

For a profiling build with samples already collected:

```sh
python3 tools/cakeprof.py --run before /path/to/before.log \
  --run after /path/to/after.log --out /path/to/new-profile-report
```

The exporter writes every 60-frame sample window and scene markers to CSV,
plus JSON with frame-weighted averages and per-window statistics. Windows
that crossed a scene transition are marked Mixed. The JSON labels median
window percentiles explicitly; they are not whole-run percentiles.
