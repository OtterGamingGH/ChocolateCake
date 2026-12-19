# ChocolateCake

Experimental PS Vita port of Plague Inc: Evolved. The primary Vita
launcher compiles the managed game code ahead of time with dn2cpp;
embedded Mono remains a separate fallback. This repository distributes
source, not the original game. The **01.25** package label is distinct
from the [0.1 release candidate notes](RELEASE-0.1-RC.md).

## Build inputs

Start with the [AOT launcher guide](AOT-LAUNCHER.md) for the primary build
and the [contributor guide](AGENTS.md) for tools and the Mono fallback. Use a matching,
locally owned PC installation of Plague Inc: Evolved and keep it read-only.
The [input SHA-256 manifest](evidence/input-sha256.txt) identifies the files
the staging script checks. The build also needs VitaSDK, the matching Vita
Mono toolchain, and the host dependencies listed in the guide.

The build artwork is included under [LiveArea](livearea/) and
[trophies](trophies/). The original game data and binaries, generated build
outputs, and historical test captures and logs are not included. Some
historical tests expect local captures and cannot run from this checkout alone.
Keep staged game files, saves, and build outputs outside the source tree.

- [Optimization guides v2 (ZIP)](ChocolateCake_Individual_Guides_v2.zip)
- [Open shader compiler and Vita3K translation fixture](tests/shader_portability/README.md)
- [dn2cpp readiness check](DN2CPP.md)
- [Opening movie and replaceable decoder](OPEN-INTRO.md)
- [Country spread renderer](tests/MAP-SPREAD.md)
- [Offline codec quality audit](CAKECODEC.md)
- [Lossless off-device transfer archives](CAKEARCHIVE.md)
- [Launch-picture shader and persistent cache](tests/open_launch_shader/README.md)
- [Offline game shader translation audit](CAKEDX.md)
- [Historical implementation notes](REFERENCE-01.24.md)
- [Physical Vita test checklist](HARDWARE.md)

## Installing or updating game data

[CakePatch](tools/cakepatch/) makes a complete `Evolved` folder from a
matching, locally owned PC installation, or applies a release overlay
to an existing pack. Original-PC extraction uses the local builder tools
(WSL on Windows); updating or packaging a cooked stage is native and needs
no Python. Use a launcher built for the generated pack ID. CakePatch
does not install a VPK or modify existing packs or saves.

## Focused regression tests

`bash tests/audio_mix.sh` checks the optimized mixer against its previous PCM
arithmetic without any game assets. `bash tests/ui_lifecycle.sh` uses Mono and
synthetic scene nodes to check callback ordering, destruction, and hierarchy
visibility against the uncached walk.

The Vita runner uses the separate PSM runtime shader compiler. The VitaSDK
vitaShaRK and SceShaccCgExt libraries are not substitutes for that module.
The open shader fixture exercises an original textured draw, not the game's
shader set or a replacement for the runtime compiler.

## License

ChocolateCake's original project-owned source code is [GPL-3.0-only](LICENSE).
[Licensing and attribution](LICENSING.md) explains what is covered.
Third-party components keep their own terms; original game content,
artwork, and trademarks are not granted under the source license.

## 0.1 release candidate

See [the RC baselines and verified release checks](RELEASE-0.1-RC.md).
