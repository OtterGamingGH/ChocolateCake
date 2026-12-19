# ChocolateCake 01.16 UI and performance audit

## What runs

The VPK and Linux builds use the new managed runtime, player, rebased bindings and identical controller archives. The native executables are from the verified 01.15 packages. There was no ARM rebuild. The working tree was recovered from the 01.15 WIP backup and the two release packages. The restored menu source produced the same six Linux frames as 01.15 before the UI changes. I also regenerated the old title, clouds, marks, hubs, logo, icon and skin assets from the game and checked them against the release. Native source recovery has not been verified by a bit-for-bit native rebuild.

Use the original external 01.01 files at `ux0:data/Evolved` on Vita. Keep the desktop compact data separate. Back up saves before installing over CHOC00001. See linux/README.md for the desktop controls.

## Original code and asset inspection

ILSpy 9.1 was used locally on the supplied Assembly-CSharp.dll, including CGSDiseaseSelectButton, CGSDiseaseSubScreen, CGSDifficultySubScreen, DifficultySelectButton, CHUDPopupSubScreen, UICenterOnChild, UIButtonColor, UISprite, UILabel, UITable, UIWidget, UIPanel and NGUIMath. The player runs original managed methods on the imported instances. The runtime supplies component identity, fonts, atlas pages, activation, transforms and rendering. The source archive includes a loader and an exporter. It excludes the original game installation and decompiler output.

The companion native audit walks the registration table of the matching 64-bit UnityPlayer.dll. Its expected SHA-256 is `35f489b6a7753d536ce2e7b1bd1f729afb8b4e70b43caaa01af03d1c20f64d6c`. The table scan yielded 312 matching entries. Bounded angr decompilation returned pseudocode for 12 transform entry points. AnimationCurve.Evaluate failed analysis. See evidence/01.16/native-selection.txt. These results cover the native binding wrappers and some calls they make. They do not establish full native engine equivalence.

| UnityPlayer entry | RVA | Relevance to this build |
| --- | --- | --- |
| Transform.get_hasChanged / set_hasChanged | 0xcdf30 / 0xcdfb0 | The exposed change flag can be read or cleared independently of a matrix query. |
| Transform.get_localToWorldMatrix / get_worldToLocalMatrix | 0xcd190 / 0xcd070 | Separate affine matrix paths. The translation column has homogeneous w of 1. |
| Transform.TransformPoint / InverseTransformPoint | 0xcd740 / 0xcd810 | Separate point paths supply an independent numerical check in the port. |
| Transform.set_localPosition / set_localScale | 0xccdc0 / 0xccfe0 | Local writes are the point where the runtime marks descendants for updates. |

The lazy matrix cache is a port optimization. The transform basis no longer comes from subtracting world positions. Same-value local writes set the public change flag. Changing an ancestor invalidates both matrices. Clearing a public flag cannot hide stale child matrices.

## Original menu paths

- The exporter reads 15 prefab trees and 252 GameObjects from sharedassets0.assets. It follows CGSDiseaseSubScreen's six serialized button references, keeps per-instance widget links, reads the table padding and panel clip parameters, and packs 94 regions into a 1024-square sheet. The original controller IDs are specific to the game build recorded in evidence/input-sha256.txt.
- Disease rows run the original SetDisease, SetLocked, SetCompletion, SetSelected, SetButtonText and UpdateScale paths. Their parent screen still uses the port's save and progression logic. The port adapts the UIButtonColor targets to its clock. A 146-unit row and 10 units of padding on either side give an 83-pixel step. Scrolling uses NGUIMath.SpringLerp with the controller's strength of 10. The scroll mask uses the serialized height of 720 and softness of 137.7, applied at vertices.
- The difficulty screen instantiates Difficulty_Selection and calls CGSDifficultySubScreen.ChooseDifficulty for standard modes. Its image adapter routes selection without a PC mouse collider. Cure's authority controller still needs integration, so Cure uses the original labels through an adapter. Difficulty is stored in difficulty.cfg. The Cheats overlay remains unavailable.
- The game calls CHUDPopupSubScreen.SetMessageLegacy on the original labels and image. The archive stores 53 event images on disk. A single resident 92-square tile handles event changes, including the Xenolith crater. Unknown icon names use the disease fallback. The probe checks the named Xenolith event and the standard disease popup.
- The scope uses the original background, both vignette objects and microscope sprites with their transform, pivot, alpha and overlay blending. The background layers are composited during export. The live mesh and lighting continue through the existing renderer. The camera, particles, animated highlights, hexagon overlay and shader timing are incomplete. Text now derives the em-to-pixel-height conversion from each font's head and hhea tables.
- Gene editing, naming, parts of the campaign HUD, the title links and other menus still use port layouts. The existing Vita menu exclusions and local trophies remain. The packaged builds are experimental.

## Validation

| Check | Result |
| --- | --- |
| Linux menu navigation | All 29 scripted routes passed. Every tracked front-end page was visited. Setup and return worked across 36 official scenarios. These are navigation checks. |
| Classic | 114 frames, saved and restored on day 9. |
| Xenolith | 114 frames, saved and restored on day 3. Two impacts and two evolution actions were recorded. |
| Music | All seven track selections passed the start and reload check. The probe verifies track identity and streaming, without assessing audible fidelity. |
| Extracted Linux archive | Both the standard shader and CC_FIXED_PREVIEW=1 reached naming through Fungus and difficulty. |
| Package integrity | The VPK passed CRC verification. All 17 managed files, the three new UI data files and the SFO matched across packages. |
| Vita3K | The emulator indexed CHOC00001 version 1.16 during staging. The host refused local socket requests and the emulator failed to log a guest start. The final event artwork was added after that attempt. No completed emulator boot or physical Vita result is claimed. |
| Wine | AF_UNIX socket creation failed with EPERM before the original could launch. The supplied screenshots served as the reference. |

The gameplay logs still contain serialization warnings for null game fields. Loading succeeded during both short probes. Long sessions, every achievement, every controller state and all event branches remain unverified.

### Visual measurement

The supplied 1920 × 1080 Fungus reference was resized to 960 × 540 with Lanczos. Two rows were removed at the top and bottom of the 960 × 544 Linux frames. The mean absolute channel error across RGB fell from 19.234 in 01.15 to 7.563 in 01.16 on a 0–255 scale. For the right-hand list the error fell from 19.657 to 7.741. The two Linux runs used `CC_TRACE_WINS=two` with `--trace CCDDC`, frame 004. The model pose and save profile differ from the reference, which shows 50% unlocked. The probe shows 33%. The measurement describes one frame. It cannot certify 1:1 behavior. See evidence/01.16/pixels.csv and the unscaled captures in that directory.

### Performance

The matrix probe uses three nested transforms, non-uniform signed scales, rotations and 64 changes. It compares transformed points against a separate point-by-point implementation. The largest disagreement fell from 0.0887394 to 0.0001230351. Median time over five Linux runs for 100,000 repeated matrix pairs fell from 156,556 to 12,916 microseconds. The older code fails the new precision threshold.

A separate six-run comparison per package measured startup and a 32-frame trace including screenshot writes. The median was 1.590 seconds in 01.15 and 1.619 seconds in 01.16. There is no demonstrated end-to-end speedup. This host uses software OpenGL. Neither result predicts Vita FPS. The command sequence was `CCDD`, then `DU` ten times, then `CXDDUUC` with `CC_TRACE_WINS=all`.

## Repeat the checks

From the extracted Linux package, use a fresh working directory for probes.

```sh
./run.sh --probe-menus
./run.sh --probe-music
CC_MATRIX_TEST=1 ./run.sh --probe
./run.sh --probe-xenolith
CC_TRACE_WINS=two ./run.sh --trace CCDDCXDDUUC
CC_TRACE_WINS=two CC_FIXED_PREVIEW=1 ./run.sh --trace CCDDCXDDUUC
```

For the native audit, install pefile and angr in an isolated Python environment. Set PLAYER to the original UnityPlayer.dll. The original assembly can be inspected with ilspycmd. Set DATA to PlagueIncEvolved_Data. Use a fresh staging directory when rebuilding so Bind.cs also installs the new PlayerPrefs.SetInt binding.

```sh
python3 tools/unity_player_audit.py "$PLAYER" --ui
python3 tools/unity_player_audit.py "$PLAYER" --select 'UnityEngine.Transform::(get_(localToWorldMatrix|worldToLocalMatrix|localScale|localRotation|hasChanged)|set_(localPosition|localScale|hasChanged)|TransformPoint|InverseTransformPoint)|UnityEngine.AnimationCurve::Evaluate' --decompile
ilspycmd -t CGSDiseaseSelectButton "$DATA/Managed/Assembly-CSharp.dll"
ilspycmd -t CGSDifficultySubScreen "$DATA/Managed/Assembly-CSharp.dll"
ilspycmd -t CHUDPopupSubScreen "$DATA/Managed/Assembly-CSharp.dll"
```
