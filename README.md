# ChocolateCake

**ChocolateCake is an experimental PlayStation Vita project with a two-part mission:**

1. **First target:** bring *Plague Inc: Evolved* to a real PS Vita and work toward a stable, playable experience.
2. **Long-term direction:** develop and improve the compatibility technology so it can be explored with other Unity-based games in the future.

The second goal is a research direction, not a promise that every Unity game will work. Unity games can differ greatly in engine versions, native plugins, graphics, audio, input, and platform services. Each title will need its own compatibility work.

This repository is a development source snapshot, not a ready-to-install release. The current source identifies itself as the **01.25 snapshot**. Some older documents describe earlier builds, so check the date and build number before relying on historical instructions.

## Original project and credit

ChocolateCake builds on the work and project originally published by **OtterGamingGH**.

- **Original creator / upstream project:** [OtterGamingGH — ChocolateCake](https://github.com/OtterGamingGH/ChocolateCake)
- **This development fork:** [Wonka15 — chocolatecake](https://github.com/Wonka15/chocolatecake)

We want to preserve the history of this project and recognize the work that made further development possible. If you fork, adapt, or build on this repository, **please keep the original attribution to OtterGamingGH visible** and include a link to the upstream project in your README or project credits. Please also credit any other contributors for the work they add.

This is a request to preserve proper project history and recognition; it does not replace or change any applicable software license or third-party notice. See [LICENSING.md](LICENSING.md) and retain the notices that accompany the code.

## Start here

New to the project? Read these in order:

1. [Beginner developer guide](DEVELOPER-GUIDE.md) — what the project does and where the code lives.
2. [Version history and compatibility timeline](VERSION-HISTORY.md) — Unity's historical Vita support, Plague Inc: Evolved releases, and ChocolateCake milestones.
3. [Version and engine baselines](BASELINES.md) — concise reference for the PC game, Unity versions and Vita-specific approach.
4. [Build and contributor guide](AGENTS.md) — required tools, environment variables and build commands.
5. [Code quality standards](CODE-QUALITY.md) — formatting, spacing, comments, logging colors and rules for human and AI contributors.
6. [Repository audit](CODE-AUDIT.md) — findings, risks, review scope and completion criteria.
7. [Licensing and attribution](LICENSING.md) — current license scope, third-party notices and what must be confirmed before adding a root license.
8. [Debugging guide](DEBUGGING.md) — searchable tags, log levels and how to report a problem.
9. [Physical Vita test checklist](HARDWARE.md) — checks that an emulator cannot replace.

## What ChocolateCake does

ChocolateCake does **not** simply rebuild the game with the old Unity editor for Vita. It runs the game's managed C# code with an embedded Mono runtime, provides the Unity features the game needs, and adapts platform-specific parts for Vita hardware. The project also contains a native Vita launcher, graphics, audio, input and packaging code.

The immediate focus is *Plague Inc: Evolved*. Over time, the compatibility work may help us investigate other Unity games, but support will depend on each game's technical requirements and must be demonstrated through testing.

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

- A matching, locally owned PC installation of *Plague Inc: Evolved*.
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

*Plague Inc: Evolved* and its original assets belong to their respective rights holders. This repository does not include the original game data or binaries. Do not redistribute proprietary game files.

Retain all third-party license files and notices when copying or modifying their corresponding components. In particular, preserve the existing notices in the repository. The current source snapshot does not assign a new project-wide license; do not assume that the absence of a top-level license grants permission to reuse all code. See [LICENSING.md](LICENSING.md) for the current status and the steps required before adding a project-wide license.
