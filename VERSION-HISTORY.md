# Version and Compatibility Timeline

This document keeps three histories separate but connected: the Unity editor's historical PlayStation Vita support, the release history of **Plague Inc: Evolved**, and the versions used by ChocolateCake. Dates and confidence labels are included so that historical facts are not confused with current project assumptions.

> **Compatibility warning:** A Unity editor version that could export a Vita build does not mean a game made with that editor will run on every Vita firmware, nor does it mean ChocolateCake uses that Unity editor. ChocolateCake's runtime approach is different.

## 1. Unity and PlayStation Vita toolchain

| Date / period | Version or event | What it means for this project | Evidence |
| --- | --- | --- | --- |
| 2018-era Unity releases | Unity 2017.4 LTS | Community reports identify this as a usable Vita development release. It is an earlier reference, not the latest known stable editor. | Community report; see sources |
| February 28, 2019 | **Unity 2018.2.21f1** | Commonly reported by Vita developers as the latest stable Unity editor version with PS Vita build support. Treat this as the **last-known stable Vita-capable editor baseline**, not as an officially confirmed Unity end-of-support announcement. | Official Unity release date; Vita support claim is community-reported |
| After 2018.2 | Later Unity releases | Do not assume later Unity versions retained the Vita platform module. No official end-of-support statement has been established in this project documentation. | Needs primary-source confirmation |

### Vita baseline interpretation

- **Historical editor baseline:** Unity 2018.2.21f1 — latest stable Vita-capable editor version reported by the Vita development community.
- **Confidence:** community-reported, not independently confirmed by a Unity support matrix or an official end-of-support notice.
- **Do not confuse this with:** PS Vita system firmware, the Unity runtime embedded in a game, or the Unity version used by the current PC release of Plague Inc: Evolved.
- Keep any archived Vita Build Support module, platform SDK, license/activation requirements, and editor installer details as separate toolchain records. The editor version alone is not a complete reproducible build environment.

## 2. Plague Inc: Evolved release timeline

This is a milestone timeline, not an exhaustive list of every hotfix. Patch numbers are included only where a primary source identifies them.

| Date | Release / version | Milestone |
| --- | --- | --- |
| February 20, 2014 | Steam Early Access | Plague Inc: Evolved enters Early Access on Steam. |
| September 18, 2015 | Xbox One release | The Evolved edition expands to Xbox One. |
| December 1, 2015 | VS mode update | Competitive multiplayer is added during the late Early Access period. |
| February 9, 2016 | Final Early Access update announced | Ndemic says the final Early Access update will arrive with the full launch. |
| February 18, 2016 | **Version 1.0** | Full PC, Mac and Linux launch; co-op multiplayer is added. Ndemic described this as the culmination of roughly two years of Early Access and 18 major Evolutions. |
| May 31, 2016 | PlayStation 4 release | Console release milestone. |
| August 2019 | Nintendo Switch release | Evolved reaches Nintendo Switch. |
| January 28, 2021 | The Cure | Cure Mode expansion is released. |
| December 15, 2025 | Outbreak Mode | A new Outbreak Mode is released. |
| April 7, 2026 | **Update 1.23** + Aliens & Anti-Vaxxers | New Xenolith disease type and six scenarios arrive with the free Leprosy scenario update. |
| August 3, 2026 | **World Update 2026** | Country and population simulation data are updated; the announcement identifies this as the 2026 World Update. |
| September 28, 2026 | Version 1.24.0.4 | Steam patch notes identify stability improvements and an engine update. |
| November 12, 2026 | **Version 1.24.0.9** | Steam patch notes identify bug fixes, quality-of-life changes, and another Unity version upgrade. The exact Unity editor/runtime version is not named in those notes. |

### Important PC version distinction

The project's current reference is Plague Inc: Evolved 1.24.0.9, based on the November 12, 2026 Steam patch notes. That does **not** establish the precise Unity version used by that build.

The repository's PARITY.md currently names Unity 6000.3.21f1 as a comparison target. An earlier public reference, PCGamingWiki's 2019.4.41f2, predates the 2026 Steam announcement that Unity was upgraded. These should remain separate records until the exact local game installation is inspected.

## 3. ChocolateCake project baseline and milestones

| Item | Current record | Status |
| --- | --- | --- |
| Project source snapshot label | 01.25 | README reference; not the game's version |
| Target PC game baseline | Plague Inc: Evolved 1.24.0.9 | Public Steam patch-note baseline; confirm against the exact local installation before a reproducible build |
| Earlier PC Unity reference | 2019.4.41f2 | Historical third-party listing; may be obsolete |
| Repository parity comparison target | 6000.3.21f1 | Stated in PARITY.md; verify against local game files |
| Historical Vita editor reference | 2018.2.21f1 | Community-reported last stable editor with Vita support |
| ChocolateCake runtime | Embedded Mono plus project-specific Unity compatibility layer | Project architecture; not a Unity 2018 Vita player build |

### ChocolateCake's approach

ChocolateCake does not simply open the Plague Inc: Evolved project in Unity 2018 and export a Vita executable. Its approach is to use managed assemblies and game data from a compatible PC game installation, execute managed code using embedded Mono, recreate the Unity-facing behavior required by the game, adapt platform services for Vita, and translate the native simulation component for Vita's ARM environment.

That means the project must track at least three independent version axes:

1. **Game build:** the exact Plague Inc: Evolved release and content snapshot.
2. **Original game engine:** the Unity version used to produce that PC build.
3. **Vita development history:** the final known Unity editor/toolchain that supported conventional Vita builds.

A change to one axis does not automatically update the others.

## 4. Reproducible baseline checklist

When a new game build is inspected, add a dated entry rather than overwriting the prior baseline.

- [ ] Record the exact Steam build ID and displayed game version.
- [ ] Record the Unity version from the game's startup log or reliable binary metadata.
- [ ] Record SHA-256 hashes for the executable, Unity player library, managed assemblies, and any native game plugin used.
- [ ] Record which files were actually used to generate the ChocolateCake staging inputs.
- [ ] Record the Vita firmware and homebrew/runtime environment used for each test separately.
- [ ] Record test results against that exact baseline, including failures and known regressions.

Never commit proprietary game executables, assemblies, assets, or data to the public repository. Store only lawful metadata, hashes, and instructions needed to identify a user's own installation.

## Sources

### Unity / Vita
- [Unity 2018.2.21f1 release notes](https://unity.com/releases/editor/whats-new/2018.2.21f1) — official release page; confirms the editor release date of February 28, 2019, but the page does not itself establish Vita module availability.
- [Vita development community discussion](https://www.reddit.com/r/vitahacks/comments/1f0oe1a/) — community report identifying 2018.2.21f1 as the latest Unity version for Vita.
- [Vita development discussion](https://www.reddit.com/r/vitahacks/comments/1e6d2tn/) — community discussion referencing Unity 2017.4.15f1 and archived Vita platform modules.

### Plague Inc: Evolved
- [Ndemic / Steam: Plague Inc: Evolved announcements and patch notes](https://store.steampowered.com/oldnews/?appgroupname=Plague+Inc%3A+Evolved&appids=246620&feed=steam_community_announcements&l=english) — primary source for Early Access-era announcements and current patch notes, including 1.24.0.9.
- [Ndemic: Version 1.0 launch announcement](https://store.steampowered.com/news/posts/?appids=246620&enddate=1457110843) — confirms the February 18, 2016 full launch and co-op update.
- [Steam store page](https://store.steampowered.com/app/246620/Plague_Inc_Evolved/) — identifies the current Steam product and official release date.
- [PCGamingWiki: Plague Inc: Evolved](https://www.pcgamingwiki.com/wiki/Plague_Inc%3A_Evolved) — third-party engine reference listing Unity 2019.4.41f2, verified January 8, 2026; this predates the later 2026 engine-upgrade announcements.

### Project records
- [BASELINES.md](BASELINES.md) — concise version and engine baseline summary.
- [PARITY.md](PARITY.md) — repository comparison target and compatibility notes.
