# Version and Engine Baselines

This page records the concise versions used as references by the project. For the chronological history of Unity's Vita support, Plague Inc: Evolved releases, and ChocolateCake milestones, see [VERSION-HISTORY.md](VERSION-HISTORY.md). This page deliberately separates confirmed project information from versions that still need to be checked against a locally owned PC installation.

## Current reference table

| Item | Version | Confidence / notes |
| --- | --- | --- |
| ChocolateCake source snapshot | 01.25 | Stated in the current README. This is a project snapshot label, not the PC game's version. |
| Plague Inc: Evolved PC release | 1.24.0.9 | Steam's November 12, 2026 patch notes identify this release and say the Unity version was upgraded. |
| PC game's Unity engine | 6000.3.21f1 | Listed as the comparison target in the repository's `PARITY.md`. Verify against the exact local game installation before treating it as the definitive current Steam build. |
| Earlier published PC engine reference | 2019.4.41f2 | PCGamingWiki records this version, verified January 8, 2026. It predates the November 2026 Steam note that says the engine was upgraded, so it may be out of date. |
| Latest stable Unity editor version reported for Vita | 2018.2.21f1 | Community-reported as the latest stable editor version with PS Vita support. Unity's official release page confirms the editor release date, but does not itself confirm the Vita module's availability. |
| ChocolateCake's Vita runtime approach | Embedded Mono + a project-specific Unity compatibility layer | This is not a conventional Unity 2018 Vita build. See the architecture summary below. |

## Important distinction: Unity for Vita vs. ChocolateCake

Unity 2018.2.21f1 is a useful historical reference for conventional Unity development targeting PS Vita. It is **not** the engine version that ChocolateCake simply embeds or uses to rebuild Plague Inc: Evolved.

ChocolateCake follows a different approach:

1. It uses the original game's managed C# assemblies and game data from a matching PC installation.
2. It executes the managed code with an embedded Mono runtime.
3. It implements the Unity behavior and APIs needed by the game.
4. It adapts graphics, input, audio, storage and other platform services for PS Vita.
5. It translates the game's native simulation plugin for the Vita's ARM platform.

The project therefore needs two separate references: the Unity version used by the PC game, and the historical Unity editor version that could target Vita. They are not interchangeable.

## What needs verification

The PC game received a Unity engine upgrade in the Steam patch notes for version 1.24.0.9. Those notes do not name the exact Unity version. The repository's `PARITY.md` names Unity 6000.3.21f1 as its comparison target, while PCGamingWiki still lists 2019.4.41f2 from an earlier verification.

To settle this, inspect the exact locally owned Steam installation used for staging and record:

- The game version shown by the executable or Steam build metadata.
- The Unity version reported by the game's own startup log, if available.
- The version metadata in the local `UnityPlayer.dll` and managed assemblies.
- SHA-256 hashes for the inspected files, so future tests use the same baseline.

Do not silently change the baseline when Steam updates the game. Record a new baseline entry and rerun the input and compatibility checks.

## Sources

- [Steam: Plague Inc: Evolved announcements and patch notes](https://store.steampowered.com/oldnews/?appgroupname=Plague+Inc%3A+Evolved&appids=246620&feed=steam_community_announcements&l=english) — November 12, 2026 notes identify version 1.24.0.9 and say Unity was upgraded, but do not state the new engine version.
- [PCGamingWiki: Plague Inc: Evolved](https://www.pcgamingwiki.com/wiki/Plague_Inc%3A_Evolved) — lists Unity 2019.4.41f2, verified January 8, 2026.
- [Unity: 2018.2.21f1 release notes](https://unity.com/releases/editor/whats-new/2018.2.21f1) — official editor release page, dated February 28, 2019.
- [Vita development community discussion](https://www.reddit.com/r/vitahacks/comments/1f0oe1a/) — community reference for Unity 2018.2.21f1 as a stable Vita-targeting version.
- [Repository parity notes](PARITY.md) — the current repository's stated PC comparison target is Unity 6000.3.21f1.
