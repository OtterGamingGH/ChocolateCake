# ChocolateCake

**ChocolateCake is an experimental PlayStation Vita project for running Plague Inc: Evolved.** The long-term goal is to make the game playable on a real PS Vita, with Vita3K used for early testing.

This repository is a development source snapshot, not a ready-to-install release. The current source identifies itself as the **01.25 snapshot**. Some older documents describe earlier builds, so check the date and build number before relying on historical instructions.

## Start here

New to the project? Read these in order:

1. [Beginner developer guide](DEVELOPER-GUIDE.md) — what the project does and where the code lives.
2. [Version and engine baselines](BASELINES.md) — the PC game, Unity versions and the Vita-specific approach.
3. [Build and contributor guide](AGENTS.md) — required tools, environment variables and build commands.
4. [Debugging guide](DEBUGGING.md) — searchable tags, log levels and how to report a problem.
5. [Physical Vita test checklist](HARDWARE.md) — checks that an emulator cannot replace.

## What ChocolateCake does

ChocolateCake does **not** simply rebuild the game with the old Unity editor for Vita. It runs the game's managed C# code with an embedded Mono runtime, provides the Unity features the game needs, and adapts platform-specific parts for Vita hardware. The project also contains a native Vita launcher, graphics, audio, input and packaging code.

That is why the exact PC game build and its managed files matter. Use a matching copy of the game that you own. Keep the original PC installation read-only. Do not commit the game's files, proprietary assets, saves, account data or generated packages.

## Main folders

| Folder | Purpose |
| --- | --- |
| `vita/` | Native PS Vita application: startup, graphics, audio, input, packaging support and platform services. |
| `runtime/` | C# runtime code that supplies game and Unity-compatible behavior. |
| `player/` | Game screens, menus, campaign flow and player-facing features. |
| `hybrid/` | Shared support code, including logging, input and serialized data helpers. |
| `plugin/` | Tools and native code for translating the game's native simulation plugin. |
| `tools/` | Build, staging, asset inspection, conversion and packaging scripts. |
| `tests/` | Automated checks, fixtures and manual test notes. |
| `linux/` | Host-side player and test tools used during development. |
| `livearea/` | PS Vita LiveArea artwork and metadata. |
| `evidence/` | Input hashes and recorded test evidence. |

See the [developer guide](DEVELOPER-GUIDE.md) for a little more detail about how these parts fit together.

## Build inputs

Start with [AGENTS.md](AGENTS.md) before building or changing code. The build uses:

- A matching, locally owned PC installation of Plague Inc: Evolved.
- VitaSDK and the matching Vita Mono toolchain.
- The host tools and libraries listed in the build guide.

The [input SHA-256 manifest](evidence/input-sha256.txt) records the expected hashes for the files checked by the staging process. A hash is a way to verify that a file matches the expected input; it does not include the game file itself.

Keep the PC game installation, staged game data, SDK, emulator modules, saves and build outputs outside the source checkout.

## Tests and device checks

Start with the focused tests listed in [AGENTS.md](AGENTS.md). For example:

```bash
bash tests/audio_mix.sh
bash tests/ui_lifecycle.sh
```

These tests cover specific components. A passing host test does not prove that the same feature works on Vita hardware.

Record results separately for:

- **Host/Linux** — fast development checks.
- **Vita3K** — emulator compatibility checks.
- **Physical PS Vita** — final hardware, performance, sound, controls and memory checks.

A successful boot is only one milestone. Our real target is a complete, stable, playable campaign.

## Useful technical references

- [Version and engine baselines](BASELINES.md)
- [Debugging and tag conventions](DEBUGGING.md)
- [Optimization guides v2](ChocolateCake_Individual_Guides_v2.zip)
- [AOT launcher notes](AOT-LAUNCHER.md)
- [dn2cpp readiness check](DN2CPP.md)
- [Offline codec audit](CAKECODEC.md)
- [Archive format notes](CAKEARCHIVE.md)
- [Shader translation audit](CAKEDX.md)
- [Historical implementation notes](REFERENCE-01.24.md)
- [Release candidate checks](RELEASE-0.1-RC.md)

## Legal and project notes

Plague Inc: Evolved and its original assets belong to their respective rights holders. This repository does not include the original game data or binaries. Follow the notices and licenses included with third-party components. The current source snapshot does not assign a new project-wide license.
