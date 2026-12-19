# Plague Inc : Evolved 01.24

## Installation

See [README.md](README.md) for the VPK and matching full or incremental data. The existing title ID and save path are unchanged. The application stores local settings and downloaded scenarios beside the player's other files in Evolved. Do not remove that directory when updating.

## What runs from the original build

The reference pass used the supplied PC installation. ILSpy read both game assemblies, Flow and the Unity modules used by those assemblies. The [module report](evidence/01.24/managed.tsv) counts references in the original IL. A call site indicates a possible dependency, not proof it has run. The native pass followed four UnityPlayer entry points into disassembly and reconstructed partial control flow. They cover AnimationCurve evaluation, Camera projection, Material colour and the Transform local-to-world matrix. Decompiled sources are not included. The port still uses its own native rendering and Unity compatibility code.

* The UI pack contains 58 serialized hierarchies with 2,943 nodes. The current loader uses the original mode previews, mission and origin widgets, Help chapters, Credits, privacy and licence pages, save and load windows, statistics and achievement panels, and scenario lists. It still supplies some list text, focus, input regions and transitions. Some routes retain custom presentation, including the tutorial, fallback notices, pause help and parts of evolution. Leaderboard and bug-report submission are offline. Multiplayer and co-op stay excluded.
* CMainNewSubScreen puts Tutorial in the Main Game preview. Press Triangle there. Square is the port's shortcut to special plagues. The game uses its own picker order in Main Game. Speed Run updates the original disease title as you move.
* The launch screen now precedes the movie. On Vita the title loads and warms up behind pic0 before AVPlayer begins. The skip no longer submits another launch image. Linux uses FFmpeg. The skip test compares the rendered image with the packaged artwork and the first revealed frame with the prepared title.
* Bubble icons use the original parent orientation, leaving pin and shadow coordinates alone. The burst uses sampled shockwave and cloud particle appearances from the supplied data. It runs from a compact sheet with the original colour selection. This is a fixed-rate approximation. Per-pixel material lighting, water, other particles and screen-space effects still differ from Unity.
* Outbreak uses the game's daily seed, modifiers, loadouts and mission initialization. The scene overrides the mission container to 1000 × 760. The score is local. The port reads the original reward bar values but has no reward-claim flow. Full end-of-run progression, including rollover, needs further testing.
* Custom Scenarios uses the original HTTPS catalog and download service. Use Left and Right for Local, Featured, New and All. Triangle pages through results. Confirm downloads the selection, then open it in Local. A worker handles the request. Text archives are restricted to recognized entries with compressed and expanded size checks. Custom images, subscription sync and account features are unsupported. Service availability, scenario dependencies and original user content vary.

## Reproducing the tests

Use [AGENTS.md](AGENTS.md) for build and probe commands. For the live test run `bash tests/scenario_download.sh "$OUT/linux"` with a network connection. It uses a temporary profile, chooses a Featured result and checks for successful download, installation and a Custom game on the map. The list can change. Run `python3 tests/bubbles.py "$stage/sce_sys/media/marks.rgba"` to check icon orientation and the effect envelope.


## Results on this build

The reference scan counted 24,417 IL references across 17 Unity assemblies from Assembly-CSharp, Assembly-CSharp-firstpass, Flow, SuperSplines and Vectrosity. To regenerate the counts, build tools/Audit.cs with Mono.Cecil, run it with a directory containing those five original DLLs and a separate output directory, then run `python3 tools/engine-references.py calls.tsv managed.tsv` on its output. Retain the original PC files separately. The [binding list](evidence/01.24/unity-bindings.txt) records the four native entry points reviewed for this release. These checks cover selected behavior. They do not measure pixel fidelity or establish full engine support.

The release reuses the unchanged 01.23 data and runtime files. The [overlay list](evidence/01.24/overlay.txt) shows the changes. Both native players use the same manifest. The [hash list](evidence/01.24/sha256.txt) includes the VPK, full data ZIP, update ZIP, Linux package and screenshot preview.

| Check | Result |
| --- | --- |
| [Linux navigation](evidence/01.24/routes.csv) | 35 routes passed. Every official scenario completed forward and backward setup. A pre-existing Portuguese localization warning appeared while testing in English. |
| [Repeated scenario entry](evidence/01.24/returns-serial.txt) | One earlier Linux build crashed during a return to the Official Scenarios list. The exact cause is unknown. The final player passed 64 returns across four concurrent processes and another 64 sequentially. Run `python3 tests/scenario_returns.py "$OUT/linux"` for the serial test. |
| [Live scenario](evidence/01.24/f-live.txt) | Featured returned eight items. After the Eruption, ID 12009, downloaded and entered a Custom campaign. |
| [Daily missions](evidence/01.24/outbreak.txt) | Three loadouts for seed 20803 reached the map with their own starting countries and five modifiers. |
| [Linux full intro](evidence/01.24/f-probe-intro.txt) and [skip](evidence/01.24/f-probe-skip.txt) | Full playback completed, with 2,309 frames decoded and 2,197 displayed in the offscreen run. Skip at frame 12 revealed the prepared menu. Both runs started a campaign and restored the day-nine save. |
| [Xenolith](evidence/01.24/f-probe-xenolith.txt) and [music](evidence/01.24/f-probe-music.txt) | Two impacts and two evolutions. Seven score streams passed selection and resume checks on dummy audio. |
| [Vita3K](evidence/01.24/f-vita.txt) | A 25-second window reached managed startup. Title presentation, movie playback, touch, network downloads, performance, native trophy unlocks and audible sound on a physical Vita are unverified. |

See the [other checks](evidence/01.24/) for the archived regression output and the symbol table for the exact ARM build. For a reproducible crash report keep the last inputs and the matching runtime.log with the build number.
