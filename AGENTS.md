# Plague Inc : Evolved contributor guide

This is the shared guide for Codex and other coding agents. Start with the current release section in [README.md](README.md) and [the implementation notes](REFERENCE-01.24.md). Older sections document earlier releases. Use the source directory that contains this file as your working directory.

**Code quality is a project requirement:** read [CODE-QUALITY.md](CODE-QUALITY.md) before editing source. It defines formatting, spacing, comment, logging/color, testing and agent hand-off standards. Follow [DEBUGGING.md](DEBUGGING.md) for stable tags and log levels.

## Before changing code

1. Check the user's requested scope, inspect the current files and preserve unrelated edits. Work from the user's matching PC installation and supplied artwork. Keep the installation read-only.
2. Save an initial checkpoint if there is no verified snapshot of the starting state. Save a separate verified source archive after **each major change**. Use a fresh label every time. Keep previous working archives intact.
3. Put archives outside the source tree. The snapshot tool includes hidden rule directories and reads every archived file back. Keep the verified archive in the project owner's Library alongside the release sources when that storage is available. Otherwise retain it in the chosen backup directory.
4. Make focused, reviewable changes. Do not reformat unrelated files or claim tests passed unless they were actually run.
5. When finished, report changed files, reasoning, exact validation commands, unrun checks, risks and next steps.

```bash
python3 tools/checkpoint.py 01.24-before-next-change --out ../backups
```

Check for generated artifacts, private credentials, saves and temporary directories before archiving. Keep the PC installation, stage, SDK, emulator modules and release binaries outside this directory.

## Where to start

| Change | Entry points | What to verify |
| --- | --- | --- |
| App identity and packaging | `vita/build.sh`, `tools/vita_package.py`, `tools/data_update.py` | TITLE and STITLE are `Plague Inc : Evolved`. Keep `CHOC00001` for install continuity. |
| Startup, video, input and sound | `vita/main.c`, `vita/intro.c`, `vita/audio.c`, `hybrid/input/`, `runtime/Controls.cs` | pic0 through loading, movie skip, native Vita IME, changing tracks, pause and resume |
| Unity bindings | `tools/Bind.cs`, `runtime/Scene.cs`, `runtime/Behaviours.cs`, `runtime/Materials.cs` | Check method signatures against the supplied DLLs. Redirect only the required native boundary on staged copies. |
| Title and setup | `runtime/TitleRoutes.cs`, `runtime/OriginalUi.cs`, `tools/ui_archive.py`, `player/Menu.cs` | Original handlers and serialized object links, first frame after navigation, locked rows, touch and button focus |
| Pause and Options | `runtime/PauseUi.cs`, `runtime/OptionsUi.cs`, `player/Pause.cs`, `player/MenuPanels.cs` | Classic and Cure layouts, save history, both cancel paths, volume endpoints |
| Renderer | `runtime/NguiMenu.cs`, `runtime/ScrollClip.cs`, `vita/graphics.c`, `vita/flow.inc`, `tools/flow_material.py` | Alpha convention, clip edges, UVs, per-instance material state, GL state after every pass |
| Campaign and plugin | `runtime/ClassicSession.cs`, `player/CampaignView.cs`, `plugin/` | Save and reload, time controls, special modes and Xenolith |
| Trophies | [TROPHIES.md](TROPHIES.md), `tools/trophy_pack.py`, `vita/trophies.c` | Stable IDs, two packs, eligibility for Fully Evolved, supplied missing icons |

## Fidelity and compatibility

Trace the original component, prefab and material first. Record the actual assembly method or serialized ID in the change notes. Keep Vita adaptations at the input, graphics, audio, storage and native service boundaries. A successful menu route only verifies navigation. Inspect the first and settled frames at 960 × 544, including curved corners, text pivot, selected states and hit boxes. Test both color themes.

Keep the data root at `ux0:data/Evolved`. The user profile and logs retain their established paths. Copy `ux0:data/ChocolateCake/runtime.log` and `runtime.previous.log` before another boot rotates the latter. Preserve saves when updating data. The launcher contains the executable, LiveArea, icons, pic0, metadata and trophies. The matching external ZIP carries the managed runtime and content.

Keep serialized versions in sync. For example, the NG18 controller archive uses three atlas pages and indexed trees. Check the exporter and reader together before changing IDs or ordering. Update the version constants in `tools/vita_package.py` when preparing a release. Every change to a staged file affects the manifest embedded in the native players. Rebuild both players from that same stage.

## 01.24 test paths

* Original menu trees are in `tools/ui_archive.py`. Check the panel bindings in `runtime/FrontWindows.cs` and the input in `player/FrontWindows.cs`. Use the serialized mission container size. The C# field defaults put a mission on the reward bar.
* Check the startup ordering with `tests/launch_frames.py` and the animation sheet with `tests/bubbles.py`. The latter expects the adjacent spread.bin file.
* The opt-in network test `bash tests/scenario_download.sh "$OUT/linux"` requests a real catalog and scenario in a disposable profile. Use the same data ZIP as the game. Keep HTTPS verification enabled and preserve the archive limits. Do not copy downloaded scenarios, user profiles or signed URLs into release evidence.

## Build from matching inputs

Use Linux with the tools and versions listed in README, including the matching hard-float Vita Mono toolchain, VitaSDK, Mono and Mono.Cecil, SDL2, libcurl development headers, desktop GL, ffmpeg, Python and the game asset decoders. Set the following variables to absolute paths before running the commands.

| Variable | Expected value |
| --- | --- |
| `PC_DATA` | Original PlagueIncEvolved_Data directory with its sibling executable |
| `CECIL` | Mono.Cecil 0.11.x DLL |
| `VITASDK` | VitaSDK prefix |
| `VITA_TC` | Extracted toolchain with lib, mono and licenses |
| `MONO_INC` | Mono development headers, usually /usr/include/mono-2.0 |
| `HOST_MONO` | Desktop Mono prefix with the three runtime libraries and license used by linux/pack_external.sh |
| `OUT` | Fresh absolute output directory outside the source tree |

```bash
set -eu
export CECIL VITASDK
export CC_PROFILE=0 CC_REQUIRE_CAPUNLOCKER=0
# For an SDK missing curl, Mbed TLS or Zstandard, install the pinned packages
# in the build SDK once with python3 tools/network-packages.py
mkdir -p "$OUT"
stage="$OUT/stage"
bash tools/stage.sh "$PC_DATA" "$stage"
bash vita/build.sh "$VITA_TC" "$MONO_INC" "$stage" "$OUT/game.vpk" "$OUT/game-data.zip"
bash linux/pack_external.sh "$stage" "$HOST_MONO" "$OUT/linux"
unzip -q "$OUT/game-data.zip" -d "$OUT/linux"
python3 tests/external_data.py "$OUT/game.vpk" "$OUT/game-data.zip" --probe "$OUT/linux"
python3 tests/water.py "$stage"
python3 tests/bubbles.py "$stage/sce_sys/media/marks.rgba"
```

Stage verifies the input hashes and expects a new directory. The Vita build adds toolchain files used by the shared data pack. Keep profile flags consistent. For an update, use `python3 tools/data_update.py OLD-data.zip NEW-data.zip update.zip` and preserve its verification result.

## Test in order

Run Linux probes from a disposable output directory. Each scripted trace uses a new profile. Use the original game via `linux/wine-reference.sh` when a working Wine environment and the matching PC installation are available.

```bash
(
    cd "$OUT/linux"
    export CC_MATRIX_TEST=1
    ./run.sh --probe
    ./run.sh --probe-menus
    ./run.sh --probe-setup
    ./run.sh --probe-music
    ./run.sh --probe-xenolith
    ./run.sh --probe-skip
    ./run.sh --probe-intro
    ./run.sh --trace CCCXCCEPUCBB
)
```

Inspect the trace logs for missing internal calls, exceptions and mismatched pack IDs. Review the saved PPMs. Music selection and dummy audio tests cannot measure audible crackle. Use [HARDWARE.md](HARDWARE.md) for console checks.

Keep Vita3K tests brief. On a headless x86_64 Linux host with restricted device monitoring, run the supplied SDL fixture with an extracted Vita3K AppDir and a local runtime ZIP containing `ur0/tai/kubridge.skprx` and `ur0/data/libshacccg.suprx`.

```bash
SMOKE_SECONDS=20 bash tests/vita3k-headless.sh "$APPDIR" "$OUT/game.vpk" "$OUT/linux/Evolved" "$MODULE_ZIP"
```

The script uses a temporary HOME, private device monitor, offscreen OpenGL and dummy audio. It preserves logs in the working directory. Keep the fixture out of the system library path, the player binaries and both release archives. A pass means the emulator reached managed startup. Record the last milestone reached separately for Linux, Vita3K and hardware.

## Hand-off

Include the exact source checkpoint, VPK, matching data, verified update when available, Linux player, hashes and test evidence. State which methods ran, which effects are approximations, and what still needs hardware. Avoid calling an extracted shader inventory or a list of reachable pages proof of visual parity.
