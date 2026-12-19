# Synthetic Vita AOT smoke

This fixture tests the compiler-to-VitaSDK path without game assets, Steamworks
or a Sony shader compiler. Use the Radical/dn2cpp pins from [the readiness
audit](../../DN2CPP.md), set the usual `RADICAL_DN2CPP` and `VITASDK` variables,
and have Mono `mcs`, .NET, CMake and Ninja on PATH:

```sh
bash tests/dn2cpp_vita_fixture/build.sh /path/to/radical /path/to/patched-dn2cpp /path/to/new-output
```

Install `build/cake_aot_fixture.vpk` in a disposable Vita3K profile and launch
title `CCAO00001`. A successful run exits 0 and writes `CC_AOT_FIXTURE_PASS`
to `ux0:data/cc-aot-fixture/log.txt`. The fixture registers a real native stack
boundary in newlib and uses Radical's existing Vita platform loader behavior
(no dynamic library loading).

The result does not verify game AOT, playable Vita3K behavior, or physical Vita
performance.

Pass `host-hooks` as a fourth argument to exercise the exact scalar
`ChocolateCake.Platform::Buttons()` and `Stick(System.Int32)` signature strings
through Radical's named native-call registry. It uses synthetic host return
values, not actual pad input. Title `CCAO00003` writes `CC_AOT_HOST_HOOK_PASS`
to `ux0:data/cc-aot-fixture/host-hook.log`. Both variants ran on Vita3K 4696.
