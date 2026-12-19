# dn2cpp readiness check

The Linux and Vita launchers still use Mono. Do not select an AOT build based
on the percentage of accepted methods: the remaining bodies must actually
emit, and serialized UI callbacks and reflection still need runtime checks.

Measured on the v2 audio/UI build (ChocolateCake `1c306b0`) with [Radical
`7ef63ac`](https://github.com/xob0t/radical/tree/7ef63ac390905a0231dbb3c22935f038c528697e),
its [pinned dn2cpp
`abfc70f`](https://github.com/takuma-komatsu/dn2cpp/tree/abfc70f3d411756154766634ff7270ac769db5d7)
and Radical's patch, using .NET SDK 11.0.101 on Linux:

- 52,651 successful bodies, 67 emission gaps, no infrastructure gaps.
- 57 of the failing bodies are in the Steamworks namespace. Other gaps touch
  Steamworks-related generics, Windows mouse callbacks, desktop process
  launching, analytics, crash metadata and scenario archive encoding.
- 193 unresolved reflection sites were reported separately. These are warnings,
  not another count of failed emitted bodies. Several involve Unity events and
  serialized callbacks.

To rerun on locally staged data, set `RADICAL_DN2CPP` to the built Radical
`dn2cpp.dll` and `PC_DATA` to the matching local `PlagueIncEvolved_Data` folder:

```sh
bash tools/dn2cpp.sh /path/to/complete/stage /path/to/new/output measure
```

The measured gate returns exit code 3 when `s0-gaps.tsv` is nonempty. This
is a diagnostic pass, not an emitted executable. Keep those per-method logs
local. Prioritize narrowing platform-only call roots already disabled by the
port. Preserve archive behavior and original UI bindings rather than stubbing
methods simply to reduce the gap count. Do not replace Mono before the
original menu paths, campaign saves and scenario routes pass on a real build.

## Experimental Vita AOT reference stage

Build the bound managed stage without exporting media, then prepare a disposable
AOT input before measurement. The normal Mono stage and release pack still
use the unmodified references.

```sh
bash tools/stage-managed.sh "$PC_DATA" /path/to/mono-stage/Managed
bash tools/stage-dn2cpp.sh /path/to/mono-stage /path/to/aot-stage
bash tools/dn2cpp.sh /path/to/aot-stage /path/to/measure-output measure
```

With the same game and toolchain pins, the combined reference stage reported
51,757 accepted bodies, 62 gaps (down from 67), and 192 reflection warnings.
Steamworks accounted for 57 gaps in this run.

- The scenario ZIP reference starts with UTF-8, the encoding already selected
  before the port reads a scenario. The exact unsigned input DLL is verified.
  The Linux installer fixture checked Unicode and nested Deflate, catalog
  enumeration, invalid metadata, duplicate names and temporary-directory cleanup.
- The AOT-only game assembly omits unshipped external Sentry tag callbacks but
  keeps local Unity crash metadata. It also removes only the two hidden desktop
  Scenario Creator launch entry points and two vendor ProMouse demo callbacks.
  The compiler still sees the live controller mouse path. No .NET safety checks,
  Steam authentication, ownership or service results are changed.

The audit still exits nonzero. No AOT ChocolateCake build is ready, and the
normal Mono build should remain the default.

## Steamworks callback flag

After applying Radical's patch to its pinned dn2cpp checkout, apply
[`dn2cpp-pinvoke-boolref.patch`](tools/patches/dn2cpp-pinvoke-boolref.patch)
to the same checkout and rebuild the Radical CLI. The patch passes an
independent native-width temporary for supported Boolean ref/out parameters.
It initializes out-only values to zero, writes back a normalized Boolean, and
leaves ambiguous `[In]`-only by-reference annotations unsupported.

On the combined stage, `Steamworks.CallbackDispatcher.RunFrame` now emits:
51,758 accepted bodies and 61 gaps, including 56 in Steamworks. Only this
one gap disappeared; there were no new gaps. The remaining reports still
include 54 diagnostics that cite the `UTF8StringHandle` marshaling boundary.
This is not Steamworks service support for Vita.

Run `bash tests/dn2cpp_boolref/run.sh` with the patched CLI for the Linux
fixture. It compares .NET's native calls to the emitted C++ with default
32-bit output, unsigned byte ref, and signed byte output. With VitaSDK,
`bash tests/dn2cpp_boolref/build-vita.sh /path/to/new-output` builds the same
emitted call sites and C functions as a VPK. Title `CCAO00002` wrote
`CC_AOT_BOOLREF_PASS` on Vita3K 4696. A separate [synthetic managed startup
fixture](tests/dn2cpp_vita_fixture/README.md) also reached exit 0 on Vita3K.
Neither fixture loads game data or verifies ChocolateCake gameplay.

## Combined zero-gap measurement

With the experimental stage and all four compiler patches applied after
Radical's upstream patch, the same game input now measures **51,807 successful
bodies, zero reported compilation gaps**, and 192 reflection warnings. The
audited gaps fell from 61 to 0: all 56 Steamworks rows and five other rows.
Apply the ChocolateCake compiler patches in this order:

1. [Native Boolean ref/out](tools/patches/dn2cpp-pinvoke-boolref.patch)
2. [Explicit Boolean widths in sequential native structs](tools/patches/dn2cpp-pinvoke-boolfield.patch)
3. [Managed equality for arrays marked ByValArray](tools/patches/dn2cpp-managed-byvalarray-equality.patch)
4. [SafeHandle lifetime around native calls](tools/patches/dn2cpp-pinvoke-safehandle.patch)

For the AOT campaign runtime, also apply
[one-dimensional array constructors](tools/patches/dn2cpp-sz-array-constructors.patch)
to the pinned dn2cpp checkout. This fifth patch changes the C++ runtime only;
relink an existing generated player without rebuilding the CLI. It gives
flat vector arrays their CLR-provided length constructor through the existing
reflection binder and array allocator. Ranked arrays retain their current
behavior; jagged arrays are outside this patch.

On Vita, also apply [Unix CoreLib mount paths](tools/patches/dn2cpp-vita-unix-path.patch)
before compiling `vita/aot`. The app-scoped build definition is intentionally
off for other Radical Vita targets. The runtime keeps slash-prefixed mount
paths intact for managed Unix code and converts them only when doing native
Vita I/O. Always regenerate the entire private AOT stage (including
its XML metadata anchor and full preservation list) from the current
tools when changing the managed player. A partial earlier stage can
produce a normal title and then fail before the first campaign.
The Vita build now checks that the generated declarations include the
string-valued XML array attribute constructor and required save/event
symbols. This is a prerequisite check, not a substitute for actually
starting a campaign and saving/reloading.

Vita AOT configuration checks that the selected checkout actually
contains this patch; the build flag alone is insufficient and otherwise a
successfully linked launcher can fail to open game content at startup.

The shared SafeHandle path retains each managed handle through the native call,
then releases it on success or failure. It does not fake Steam responses or
provide the native Steamworks service on Vita. The Linux native fixture checks
duplicate acquisition, disposal in a callback, failure cleanup and last error.
The [Workshop-layout native fixture](tests/dn2cpp_ugc/README.md) passed on Linux
and Vita3K for explicit Boolean fields and fixed inline arrays. Managed
collection equality still uses reference identity for those array fields.

In the experimental stage only, the optional Steam warning sink is not
registered and Windows-only OS cursor warps are omitted. Steam initialization,
ownership and auth behavior are not rewritten; the original Windows and Mono
inputs are untouched. Unity form classification uses a managed encoding loop
instead of assuming the runtime's string layout, matching the original module
on 44 test cases. The native Linux collection fixture passed too.

Zero measured gaps do not imply a linked game. Dynamic reflection, native
imports and the ChocolateCake launcher are separate runtime gates. The release
continues to use Mono until those paths are verified.

## Full C++ emission

The combined compiler completed real (non-measure) generation as well: 350
C++ translation units, with 192 unresolved reflection warnings retained. The
generated files are not included in the repository. One generated Steam/UGC
translation unit also passed syntax checks with Linux GCC and VitaSDK ARM GCC. Classic and Xenolith
save/reload probes on the unchanged Mono build still pass.

To begin checking the next boundary, the Vita3K AOT fixture also exercised the
named native-call registry with the exact `Platform::Buttons()` and
`Platform::Stick(System.Int32)` signatures using synthetic return values.
The real launcher still needs its Mono-specific string/array and engine services
adapted to dn2cpp before an AOT game boot can be claimed.
