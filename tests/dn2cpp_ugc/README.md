# Native-layout Boolean field regression

A real C library independently pins the ABI of a sequential Pack=8 struct with signed 1-byte, unsigned 1-byte and default 4-byte Boolean fields, an inline 129-byte array, a nested blittable 64-bit struct and a trailing integer. It checks out and ref flows, noncanonical native true values, and normalization on copy-in. The compiler must keep rejecting an invalid I2 descriptor and an explicit layout it cannot represent. No Steam client, game data, firmware or shaders are used.

Build using the normal `RADICAL_DN2CPP` (including `dn2cpp-pinvoke-boolfield.patch`) and `VITASDK` environment:

```sh
bash tests/dn2cpp_ugc/build.sh /path/to/radical /path/to/dn2cpp /new/fixture-out
bash tests/dn2cpp_ugc/run-vita3k.sh /path/to/AppDir /new/fixture-out/build/cake_aot_fixture.vpk \
    tests/headless_devices.c /new/vita3k-profile
```

The first command runs the fixture on Linux under CoreCLR, checks the negative compiler audit, then builds its emitted code with VitaSDK. The second runs the actual AOT binary in Vita3K and requires both `CC_AOT_UGC_PASS` and app exit 0. This verifies the compiler's ABI marshaling, not Steam connectivity or game behavior.

To run the emitted code on Linux as well, use the same fixture output and a new build path:

```sh
bash tests/dn2cpp_ugc/run-linux-emitted.sh /path/to/radical /path/to/dn2cpp \
    /new/fixture-out /new/linux-runner
```

This standalone diagnostic uses the vendored upstream GC API required by the Radical bridge. It does not change the release runtime configuration.
