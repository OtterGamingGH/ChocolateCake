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
