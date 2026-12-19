# Vita trophies in 01.22

Both packs use [the supplied title description](trophies/title-detail.txt) in TROP.SFM. This update keeps both NP IDs and slot assignments from 01.21. The shell may cache the older text. Preserve existing trophy records.

The Vita needs [NoTrpDrm](https://github.com/Rinnegatamante/NoTrpDrm) under `*main` for the native sets. The plugin is separate. The game keeps local records even if the native service is unavailable. No PSN sync is assumed.

| Title | Communication ID | Bronze | Silver | Gold | Platinum |
| --- | --- | ---: | ---: | ---: | ---: |
| Plague Inc Evolved Trophy Pack 1 | CHOC00001_01 | 75 | 52 | 1 | 0 |
| Plague Inc Evolved Trophy Pack 2 | CHOC00001_02 | 71 | 28 | 7 | 1 |

## Migration and platinum

The app title ID stays CHOC00001. The 01.20 pack used CHOC00001_00 and mapped slot 122 to Co-Op Mode. Both current packs use fresh communication numbers to prevent that old slot from unlocking an unrelated trophy. The adapter replays eligible `.award` files in `ux0:data/Evolved/trophies/` using the game's identifiers. Preserve that directory. An old system list may still appear and some notifications may repeat on first launch. A system-only unlock with no local record cannot be migrated by this build.

Pack 2 trophy 000 is **Fully Evolved** with the description **Unlock all other Trophies**. The app never submits platinum directly. All 106 other Pack 2 trophies reference that parent. One of them is **Trophy Pack 1 Complete**. The worker must confirm all 128 bits in Pack 1 with a fresh system read before awarding that prerequisite. Queued or failed requests never qualify. This works in the host mock whichever pack is finished first. Setup runs separately for each set and a missing set prevents early platinum. Reopening retries existing local awards.

The in-game list uses the 233 eligible PC achievements plus Fully Evolved. It recalculates local completion even when an old 145.award is present. A stale 250.award cannot count. System progress can lag local progress when setup or an unlock fails. The PC catalog retains 247 rows for source auditing. Multiplayer (10), the original tutorial, Workshop publication and Co-Op Mode are omitted from the port's list and both packs. The original name Co-Op Mode refers to the Anti-Vax scenario. The scenario itself remains available. Highway to Hell and Connect the Dots are included.

## Progress and grades

- [Pack 1](trophies/vita.tsv) and [Pack 2](trophies/vita2.tsv) map native index, game enum value, API key and grade. The synthetic Pack 1 completion entry uses 65535 internally.
- [Grades and rationale](trophies/grades.tsv) matches 79 PC names to the [PS4 set](https://platpursuit.com/games/NPWR10853_00/), of which 78 remain after excluding Co-Op Mode. Other grades are port choices based on the [achievement guide](https://steamcommunity.com/sharedfiles/filedetails/?id=583661612) and [Steam completion rates](https://steamcommunity.com/stats/246620/achievements/). The four streak challenges distinguish Normal and Mega-Brutal. Other criteria include multi-step events, three biohazards and all-disease challenges.
- Standard disease ratings are read on start and after classic victories. After unlocking cheats, the lower centre button on the classic difficulty screen cycles Off, Shuffle Strain and Lucky Dip Strain. A loss in that strain resets its streak. Five Mega-Brutal wins also count toward the Normal streak. Strain wins cannot grant ordinary victory trophies, genes or standard progress.
- Official three-biohazard wins create individual scenario and disease records for new runs. A prior ordinary victory alone cannot reconstruct a three-biohazard score. Separate playthroughs of every PC event are still unverified.

## Artwork

[Source files](trophies/supplied.tsv) list the 17 supplied images. The build hashes them and compares the 16 JPEGs with the recorded Steam checksums. Connect the Dots arrived as a WebP and has its own checksum. The supplied banner retains its 320×176 pixels. The 56×56 platinum image is resized to 240×240 for the system and 64×64 in the local bank. The old in-game Fully Evolved tile identifies the Pack 1 completion trophy. Optionally point CC_TROPHY_ICONS at a directory of original Steam-filename JPGs to override matching supplied images. Incorrect hashes stop the build.

## Compatibility checks

Compared [Human Resource Machine v.1.3.1](https://github.com/Rinnegatamante/hrm-vita/releases/tag/v.1.3.1) and [Golden Balloon](https://github.com/zm2283145/goldenballoon-vita-port/releases/tag/vita-next). The [comparison](evidence/01.21/reference.txt) checks the v2 TRP directory, digest, manifest order, NP ID and image dimensions. Those releases each contain one pack. They cannot establish two-context hardware compatibility. Like HRM, the adapter creates and destroys a handle for each unlock.

On a Vita, check runtime.log for both `NP Trophy: ready, CHOC00001_01` and `NP Trophy: ready, CHOC00001_02`. Earn an award, reopen the game and confirm it persists without a duplicate notification. The emulator test did not reach guest startup. Both context setup and automatic system platinum still need console validation.

Run the following from the source directory with a compiled stage.

```bash
cc -std=c11 -O2 -Wall -Werror -Istage tests/trophy_service.c -o /tmp/cake-np-test
/tmp/cake-np-test
python3 tests/trophy_reference.py /path/to/HRM.vpk /path/to/GoldenBalloon.vpk ChocolateCake-01.22.vpk
python3 tests/trophy_pixels.py ChocolateCake-01.22.vpk ChocolateCake-01.22-data.zip
python3 tests/trophies.py ChocolateCake-01.22.vpk stage ChocolateCake-01.22-Linux-x86_64
bash tests/victory_awards.sh stage ChocolateCake-01.22-Linux-x86_64
```

### Upgrading from a Mono build

The AOT build keeps a separate campaign profile under
`ux0:data/ChocolateCake/AOT`. At startup it can import eligible legacy
local `.award` markers from `ux0:data/Evolved/trophies` if they are
missing in the AOT profile. It does not import saves, settings, scenario
records, or legacy platinum. Local eligibility and normal native trophy
queue rules still apply. The Linux restart/import test verifies local
award visibility and persistence, not a physical Vita notification.
