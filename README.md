# ChocolateCake

Experimental PS Vita port of Plague Inc: Evolved. This repository contains the
**01.25 source snapshot**, not an installable release. Some historical documents
describe 01.24 or older builds.

## Build inputs

Start with the [contributor and build guide](AGENTS.md). Use a matching,
locally owned PC installation of Plague Inc: Evolved and keep it read-only.
The [input SHA-256 manifest](evidence/input-sha256.txt) identifies the files
the staging script checks. The build also needs VitaSDK, the matching Vita
Mono toolchain, and the host dependencies listed in the guide.

Original game data, generated binaries, test captures and logs, and the
packaged artwork are not included. Before running the full packager, locally
supply artwork you have permission to use at the paths expected by
[the LiveArea script](tools/livearea.py) and [the trophy scripts](TROPHIES.md):
`livearea/icon0.png`, `livearea/pic0.png`, the background and startup images
under `livearea/livearea/contents/`, and the trophy icon set, banner and
platinum tile under `trophies/`. Some historical tests expect the original
artwork or test captures and cannot run from this checkout alone. Staged game
files, saves, and build outputs should stay outside the source tree.

- [Optimization guides v2 (ZIP)](ChocolateCake_Individual_Guides_v2.zip)
- [Historical implementation notes](REFERENCE-01.24.md)
- [Physical Vita test checklist](HARDWARE.md)

Plague Inc: Evolved and its assets belong to their respective rights holders.
Third-party component notices, including [Radical's license](hybrid/LICENSE),
remain with the corresponding code. This snapshot does not assign a new
project-wide license.
